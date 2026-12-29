using System.Collections.Generic;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.Net;
using UnityEngine;

namespace RelicRumble.UI
{
    /// <summary>
    /// Crisp world-to-screen floating combat callouts (DEFLECTED!, CLASH!, AEGIS BLOCK!, SAVED!)
    /// that rise and fade above the action without cluttering the HUD.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class FloatingTextOverlay : MonoBehaviour
    {
        private class PopupEntry
        {
            public GUIContent Text;
            public Vector3 WorldPos;
            public Color Color;
            public float Elapsed;
            public float Duration;
        }

        public static FloatingTextOverlay Instance { get; private set; }

        private readonly List<PopupEntry> _entries = new List<PopupEntry>();
        private string _fontFor;
        private GUIStyle _style;
        private PartyHudUI _hud;
        private readonly List<Rect> _labels = new();

        private void Awake()
        {
            Instance = this;
            useGUILayout = false;
        }

        public static void Spawn(Vector3 worldPos, string text, Color color, float duration = 0.95f)
        {
            if (!OnlineFx.Text(worldPos, text, color, duration)) return;
            if (Instance == null || string.IsNullOrEmpty(text)) return;
            float scale = Mathf.Clamp(ConfigManager.Current.arena.fighterScale, 0.55f, 1.4f);
            Instance._entries.Add(new PopupEntry
            {
                Text = new GUIContent(Words.Show(text)),
                WorldPos = worldPos + Vector3.up * (1.9f * scale),
                Color = Inks.Snap(color),
                Elapsed = 0f,
                Duration = Mathf.Max(0.3f, duration)
            });
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                _entries[i].Elapsed += dt;
                _entries[i].WorldPos += Vector3.up * (1.25f * dt);
                if (_entries[i].Elapsed >= _entries[i].Duration)
                {
                    _entries.RemoveAt(i);
                }
            }
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || _entries.Count == 0) return;
            var cam = Camera.main;
            if (cam == null) return;
            var match = MatchManager.Instance;
            if (match == null || match.IsFrozen ||
                (match.State != MatchState.Playing && match.State != MatchState.RoundOver)) return;

            if (_style == null)
            {
                _hud = GetComponent<PartyHudUI>();
                _style = new GUIStyle(GUI.skin.label)
                {
                    wordWrap = false,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _style.normal.textColor = Color.white;
            }
            if (_fontFor != Words.Code)
            {
                _fontFor = Words.Code;
                _style.font = Words.LoadFont("Alegreya");
            }

            float scale = Screen.height / 720f;
            _style.fontSize = Mathf.Max(10, Mathf.RoundToInt(14 * scale * PersonalSettings.Current.textScale));
            _labels.Clear();
            if (_hud != null) _hud.ReserveHealthLabels(_labels);
            // Keep the newest hit nearest the fighter. Stack older messages above it.
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                var e = _entries[i];
                Vector3 sp = cam.WorldToScreenPoint(e.WorldPos);
                if (sp.z <= 0f) continue;

                float alpha = Mathf.Clamp01((1f - e.Elapsed / e.Duration) * 2f);
                var size = _style.CalcSize(e.Text);
                float w = size.x + 10 * scale;
                float h = size.y + 2 * scale;
                var box = new Rect(Mathf.Clamp(sp.x - w / 2, 0, Screen.width - w),
                    Screen.height - sp.y - 28 * scale - h, w, h);
                for (int j = 0; j < _labels.Count; j++)
                {
                    if (!box.Overlaps(_labels[j])) continue;
                    box.y = _labels[j].y - h - 2 * scale;
                    j = -1;
                }
                if (box.y < 98 * scale) continue;
                _labels.Add(box);

                Color prev = GUI.color;
                GUI.color = new Color(.05f, .035f, .06f, alpha * .84f);
                GUI.DrawTexture(box, Texture2D.whiteTexture);
                Color ink = e.Color;
                ink.a = alpha;
                GUI.color = ink;
                GUI.Label(box, e.Text, _style);
                GUI.color = prev;
            }
        }
    }
}
