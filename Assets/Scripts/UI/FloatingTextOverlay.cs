using System.Collections.Generic;
using RelicFu.Config;
using RelicFu.Core;
using UnityEngine;

namespace RelicFu.UI
{
    /// <summary>
    /// Crisp world-to-screen floating combat callouts (DEFLECTED!, CLASH!, AEGIS BLOCK!, SPLIT RELIC!)
    /// that rise and fade above the action without cluttering the HUD.
    /// </summary>
    public class FloatingTextOverlay : MonoBehaviour
    {
        private class PopupEntry
        {
            public string Text;
            public Vector3 WorldPos;
            public Color Color;
            public float Elapsed;
            public float Duration;
        }

        public static FloatingTextOverlay Instance { get; private set; }

        private readonly List<PopupEntry> _entries = new List<PopupEntry>();
        private GUIStyle _style;
        private GUIStyle _shadowStyle;

        private void Awake()
        {
            Instance = this;
        }

        public static void Spawn(Vector3 worldPos, string text, Color color, float duration = 0.95f)
        {
            if (Instance == null || string.IsNullOrEmpty(text)) return;
            float scale = Mathf.Clamp(ConfigManager.Current.arena.fighterScale, 0.55f, 1.4f);
            Instance._entries.Add(new PopupEntry
            {
                Text = text,
                WorldPos = worldPos + Vector3.up * (1.9f * scale),
                Color = color,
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
            if (_entries.Count == 0 || Camera.main == null) return;

            if (_style == null)
            {
                Font font = VisualFactory.GetDefaultFont();
                _style = new GUIStyle(GUI.skin.label)
                {
                    font = font,
                    fontSize = 18,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _shadowStyle = new GUIStyle(_style);
                _shadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            }

            Camera cam = Camera.main;
            for (int i = 0; i < _entries.Count; i++)
            {
                var e = _entries[i];
                Vector3 sp = cam.WorldToScreenPoint(e.WorldPos);
                if (sp.z <= 0f) continue;

                float alpha = 1f - Mathf.Clamp01(e.Elapsed / e.Duration);
                float gx = sp.x - 130f;
                float gy = (Screen.height - sp.y) - 16f;

                Color prev = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, alpha * 0.85f);
                GUI.Label(new Rect(gx + 2f, gy + 2f, 260f, 32f), e.Text, _shadowStyle);

                GUI.color = new Color(e.Color.r, e.Color.g, e.Color.b, alpha);
                _style.normal.textColor = Color.white;
                GUI.Label(new Rect(gx, gy, 260f, 32f), e.Text, _style);
                GUI.color = prev;
            }
        }
    }
}
