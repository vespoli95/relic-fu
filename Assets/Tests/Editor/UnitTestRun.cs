using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace RelicFu.Tests
{
    /// <summary>
    /// Runs every unit test for GitHub. In the Editor, use Window > General > Test Runner instead.
    /// Unity -batchmode -projectPath . -executeMethod RelicFu.Tests.UnitTestRun.RunFromCli (without -quit)
    /// </summary>
    public static class UnitTestRun
    {
        public static void RunFromCli()
        {
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            // The lowest priority, so the coverage report is written before this closes Unity.
            api.RegisterCallbacks(new Report(), -1000);
            api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode, assemblyNames = new[] { "Assembly-CSharp-Editor" } }));
        }

        private class Report : ICallbacks
        {
            public void RunStarted(ITestAdaptor tests) => Debug.Log($"Running {tests.TestCaseCount} unit tests");
            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result)
            {
                if (result.HasChildren) return;
                Debug.Log($"UNIT {result.TestStatus} {result.Duration:0.0}s {result.FullName}");
                // GitHub turns this line into a note on the run's page.
                if (result.TestStatus == TestStatus.Failed)
                    Debug.Log($"::error title=Unit test failed::{result.Name}: {result.Message?.Trim().Replace("\n", " ")}\n{result.StackTrace}");
            }

            public void RunFinished(ITestResultAdaptor result)
            {
                Debug.Log($"Unit tests: {result.PassCount} passed, {result.FailCount} failed in {result.Duration:0}s");
                EditorApplication.Exit(result.FailCount == 0 && result.PassCount > 0 ? 0 : 1);
            }
        }
    }
}
