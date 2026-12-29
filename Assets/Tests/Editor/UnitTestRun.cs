using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace RelicRumble.Tests
{
    /// <summary>
    /// Runs every unit test (or one deterministic shard via -testShard &lt;i&gt;/&lt;n&gt;) for GitHub.
    /// In the Editor, use Window &gt; General &gt; Test Runner instead.
    /// Unity -batchmode -projectPath . -executeMethod RelicRumble.Tests.UnitTestRun.RunFromCli (without -quit)
    /// </summary>
    public static class UnitTestRun
    {
        private const string TestAssembly = "Assembly-CSharp-Editor";

        internal readonly struct TestCaseRecord
        {
            public readonly string FullName;
            public readonly string ClassName;
            public readonly string Name;
            public readonly double Duration;
            public readonly bool Failed;
            public readonly string Message;
            public readonly string StackTrace;

            public TestCaseRecord(string fullName, string className, string name, double duration, bool failed, string message, string stackTrace)
            {
                FullName = fullName;
                ClassName = className;
                Name = name;
                Duration = duration;
                Failed = failed;
                Message = message;
                StackTrace = stackTrace;
            }
        }

        public static void RunFromCli()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (!ParseShard(args, out int shard, out int total, out string error))
            {
                Debug.Log($"::error title=Invalid test shard::{error}");
                EditorApplication.Exit(1);
                return;
            }

            string reportDir = GetArgValue(args, "-coverageResultsPath") ?? "coverage";
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            // The lowest priority, so the coverage report is written before this closes Unity.
            api.RegisterCallbacks(new Report(shard, total, reportDir), -1000);

            if (total == 1)
            {
                api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode, assemblyNames = new[] { TestAssembly } }));
                return;
            }

            api.RetrieveTestList(TestMode.EditMode, root =>
            {
                var all = new List<string>();
                CollectLeafTests(root, false, all);
                string[] selected = SelectShard(all, shard, total);
                Debug.Log($"Shard {shard}/{total}: selected {selected.Length} of {all.Count} unit tests");
                if (selected.Length == 0)
                {
                    Debug.Log($"::error title=Empty test shard::Shard {shard}/{total} matched 0 tests (out of {all.Count}).");
                    EditorApplication.Exit(1);
                    return;
                }
                api.Execute(new ExecutionSettings(new Filter
                {
                    testMode = TestMode.EditMode,
                    assemblyNames = new[] { TestAssembly },
                    testNames = selected
                }));
            });
        }

        internal static bool ParseShard(string[] args, out int shard, out int total, out string error)
        {
            shard = 1;
            total = 1;
            error = null;
            if (args == null) return true;

            int index = -1;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-testShard", StringComparison.OrdinalIgnoreCase))
                {
                    index = i;
                    break;
                }
            }
            if (index < 0) return true;

            if (index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1]))
            {
                error = "Missing value after -testShard. Expected <shard>/<total>, e.g. 1/3.";
                return false;
            }

            string raw = args[index + 1].Trim();
            string[] parts = raw.Split('/');
            if (parts.Length != 2
                || !int.TryParse(parts[0], out shard)
                || !int.TryParse(parts[1], out total)
                || total < 1
                || shard < 1
                || shard > total)
            {
                error = $"Invalid -testShard value '{raw}'. Expected <shard>/<total> with 1 <= shard <= total.";
                return false;
            }
            return true;
        }

        internal static string[] SelectShard(IEnumerable<string> testNames, int shard, int total)
        {
            string[] sorted = (testNames ?? Array.Empty<string>())
                .Where(name => !string.IsNullOrEmpty(name))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
            if (total <= 1) return sorted;

            var chosen = new List<string>();
            for (int i = 0; i < sorted.Length; i++)
            {
                if (i % total == shard - 1) chosen.Add(sorted[i]);
            }
            return chosen.ToArray();
        }

        internal static string BuildJUnitXml(int shard, int total, IReadOnlyList<TestCaseRecord> cases, double totalDuration)
        {
            IReadOnlyList<TestCaseRecord> list = cases ?? Array.Empty<TestCaseRecord>();
            int failures = list.Count(c => c.Failed);
            var suite = new XElement("testsuite",
                new XAttribute("name", $"RelicRumble.UnitTests.Shard{shard}"),
                new XAttribute("tests", list.Count),
                new XAttribute("failures", failures),
                new XAttribute("time", totalDuration.ToString("0.000", CultureInfo.InvariantCulture)));
            suite.Add(new XAttribute("properties", $"{shard}/{total}"));

            foreach (TestCaseRecord c in list)
            {
                var node = new XElement("testcase",
                    new XAttribute("classname", c.ClassName ?? ""),
                    new XAttribute("name", c.Name ?? c.FullName ?? ""),
                    new XAttribute("time", c.Duration.ToString("0.000", CultureInfo.InvariantCulture)));
                if (c.Failed)
                {
                    node.Add(new XElement("failure",
                        new XAttribute("message", c.Message ?? "Failed"),
                        c.StackTrace ?? ""));
                }
                suite.Add(node);
            }
            return new XDocument(suite).ToString();
        }

        private static (string className, string methodName) SplitTestName(string fullName, string fallbackName)
        {
            if (string.IsNullOrEmpty(fullName)) return (TestAssembly, fallbackName ?? "");
            int paren = fullName.IndexOf('(');
            string head = paren >= 0 ? fullName.Substring(0, paren) : fullName;
            int dot = head.LastIndexOf('.');
            if (dot <= 0) return (TestAssembly, fullName);
            return (head.Substring(0, dot), fullName.Substring(dot + 1));
        }

        private static void CollectLeafTests(ITestAdaptor node, bool inAssembly, List<string> names)
        {
            if (node == null) return;
            bool inside = inAssembly || (node.IsTestAssembly && string.Equals(
                Path.GetFileNameWithoutExtension(node.Name ?? ""),
                TestAssembly,
                StringComparison.OrdinalIgnoreCase));
            if (!node.HasChildren)
            {
                if (inside && !node.IsSuite && !string.IsNullOrEmpty(node.FullName)) names.Add(node.FullName);
                return;
            }
            if (node.Children == null) return;
            foreach (ITestAdaptor child in node.Children) CollectLeafTests(child, inside, names);
        }

        private static string GetArgValue(string[] args, string flag)
        {
            if (args == null) return null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(args[i + 1]))
                    return args[i + 1].Trim();
            }
            return null;
        }

        private class Report : ICallbacks
        {
            private readonly int _shard;
            private readonly int _total;
            private readonly string _reportDir;
            private readonly List<string> _failures = new();
            private readonly List<TestCaseRecord> _cases = new();

            public Report(int shard, int total, string reportDir)
            {
                _shard = shard;
                _total = total;
                _reportDir = string.IsNullOrWhiteSpace(reportDir) ? "coverage" : reportDir;
            }

            public void RunStarted(ITestAdaptor tests) => Debug.Log($"Running {tests.TestCaseCount} unit tests (shard {_shard}/{_total})");
            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result)
            {
                if (result.HasChildren) return;
                Debug.Log($"UNIT {result.TestStatus} {result.Duration:0.0}s {result.FullName}");
                bool failed = result.TestStatus == TestStatus.Failed;
                string message = result.Message?.Trim().Replace("\n", " ");
                var (className, methodName) = SplitTestName(result.FullName, result.Name);
                _cases.Add(new TestCaseRecord(result.FullName, className, methodName, result.Duration, failed, message, result.StackTrace));

                // GitHub turns this line into a note on the run's page.
                if (failed)
                {
                    Debug.Log($"::error title=Unit test failed::{result.Name}: {message}\n{result.StackTrace}");
                    _failures.Add($"FAIL {result.FullName}: {message}\n{result.StackTrace}".TrimEnd());
                }
            }

            public void RunFinished(ITestResultAdaptor result)
            {
                string summary = $"Unit tests (shard {_shard}/{_total}): {result.PassCount} passed, {result.FailCount} failed in {result.Duration:0}s";
                Debug.Log(summary);
                try
                {
                    Directory.CreateDirectory(_reportDir);
                    string logPath = Path.Combine(_reportDir, $"unit-tests-shard-{_shard}.txt");
                    var lines = new List<string> { summary };
                    lines.AddRange(_failures);
                    File.WriteAllLines(logPath, lines);

                    string junitPath = Path.Combine(_reportDir, $"junit-shard-{_shard}.xml");
                    File.WriteAllText(junitPath, BuildJUnitXml(_shard, _total, _cases, result.Duration));
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"Could not write unit test shard log: {e.Message}");
                }
                EditorApplication.Exit(result.FailCount == 0 && result.PassCount > 0 ? 0 : 1);
            }
        }
    }

    public class UnitTestRunTests
    {
        [Test]
        public void ParseShardDefaultsToSingleShardWhenOmitted()
        {
            Assert.IsTrue(UnitTestRun.ParseShard(new[] { "-batchmode" }, out int shard, out int total, out string error));
            Assert.AreEqual(1, shard);
            Assert.AreEqual(1, total);
            Assert.IsNull(error);
        }

        [Test]
        public void ParseShardParsesValidSpecAndRejectsInvalidOnes()
        {
            Assert.IsTrue(UnitTestRun.ParseShard(new[] { "-testShard", "2/3" }, out int shard, out int total, out string error));
            Assert.AreEqual(2, shard);
            Assert.AreEqual(3, total);
            Assert.IsNull(error);

            string[][] invalid =
            {
                new[] { "-testShard" },
                new[] { "-testShard", "" },
                new[] { "-testShard", "2" },
                new[] { "-testShard", "0/3" },
                new[] { "-testShard", "4/3" },
                new[] { "-testShard", "1/0" },
                new[] { "-testShard", "a/b" },
            };
            foreach (string[] args in invalid)
            {
                Assert.IsFalse(UnitTestRun.ParseShard(args, out _, out _, out string badError), string.Join(" ", args));
                Assert.IsNotEmpty(badError);
            }
        }

        [Test]
        public void SelectShardPartitionsEveryTestExactlyOnce()
        {
            string[] names = { "T5", "T1", "T4", "T2", "T3", "T2", "T6", "T7" };
            CollectionAssert.AreEqual(new[] { "T1", "T2", "T3", "T4", "T5", "T6", "T7" }, UnitTestRun.SelectShard(names, 1, 1));

            var combined = new List<string>();
            for (int shard = 1; shard <= 3; shard++)
            {
                string[] part = UnitTestRun.SelectShard(names, shard, 3);
                Assert.IsNotEmpty(part);
                combined.AddRange(part);
            }
            CollectionAssert.AreEquivalent(new[] { "T1", "T2", "T3", "T4", "T5", "T6", "T7" }, combined);
            Assert.AreEqual(7, combined.Count);
        }

        [Test]
        public void BuildJUnitXmlIncludesPassedAndFailedCases()
        {
            var cases = new[]
            {
                new UnitTestRun.TestCaseRecord("RelicRumble.Tests.A.Pass", "RelicRumble.Tests.A", "Pass", 1.25, false, null, null),
                new UnitTestRun.TestCaseRecord("RelicRumble.Tests.B.Fail", "RelicRumble.Tests.B", "Fail", 0.5, true, "expected 1", "at Line 42"),
            };
            string xml = UnitTestRun.BuildJUnitXml(2, 3, cases, 1.75);
            XDocument doc = XDocument.Parse(xml);
            XElement suite = doc.Root;
            Assert.IsNotNull(suite);
            Assert.AreEqual("testsuite", suite.Name.LocalName);
            Assert.AreEqual("2", suite.Attribute("tests")?.Value);
            Assert.AreEqual("1", suite.Attribute("failures")?.Value);
            Assert.AreEqual("1.750", suite.Attribute("time")?.Value);

            var nodes = suite.Elements("testcase").ToList();
            Assert.AreEqual(2, nodes.Count);
            Assert.IsNull(nodes[0].Element("failure"));
            XElement failure = nodes[1].Element("failure");
            Assert.IsNotNull(failure);
            Assert.AreEqual("expected 1", failure.Attribute("message")?.Value);
            Assert.AreEqual("at Line 42", failure.Value);
        }
    }
}
