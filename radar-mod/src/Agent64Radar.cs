using System;
using System.Collections.Generic;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.SceneManagement;
using ModKit;

namespace Agent64Radar
{
    [BepInPlugin("com.gugu.agent64.radar", "Agent64 Radar", "1.1.0")]
    public class RadarPlugin : BasePlugin
    {
        public static ManualLogSource L;
        public static ConfigFile Cfg;

        public override void Load()
        {
            L = Log;
            Cfg = Config;
            RadarBehaviour.InitConfig(Config);
            AddComponent<RadarBehaviour>();
            L.LogInfo("[Radar] loaded");
        }
    }

    public class RadarBehaviour : MonoBehaviour
    {
        public RadarBehaviour(IntPtr ptr) : base(ptr) { }

        // ---------------- config ----------------
        private static ConfigEntry<bool> CfgEnabled;
        private static ConfigEntry<bool> CfgEnemies;
        private static ConfigEntry<bool> CfgObjectives;
        private static ConfigEntry<bool> CfgSecrets;
        private static ConfigEntry<bool> CfgCircle;
        private static ConfigEntry<float> CfgRange;
        private static ConfigEntry<string> CfgKey;
        private static ConfigEntry<float> CfgScale;

        private bool _kAuto = true;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern uint GetDpiForSystem();

        public static void InitConfig(ConfigFile c)
        {
            CfgEnabled = c.Bind<bool>("General", "Enabled", true, "Radar master switch. Toggle in game with ToggleKey.");
            CfgEnemies = c.Bind<bool>("General", "MarkNearestEnemy", true, "Mark the enemy closest to the player.");
            CfgObjectives = c.Bind<bool>("General", "MarkCurrentObjective", true, "Mark all targets of the current objective (in mission order).");
            CfgSecrets = c.Bind<bool>("General", "MarkSecrets", true, "Mark the hidden Face collectibles (destroying one unlocks a contract).");
            CfgCircle = c.Bind<bool>("General", "RadarCircle", true, "Draw the circular radar in the bottom-right corner.");
            CfgRange = c.Bind<float>("General", "RadarRangeMeters", 60f, "World radius (meters) mapped to the radar circle edge.");
            CfgKey = c.Bind<string>("General", "ToggleKey", "F8", "Key that toggles the radar on/off (Unity KeyCode name).");
            CfgScale = c.Bind<float>("General", "HudScaleOverride", 0f, "0 = auto (96 / system DPI). Set e.g. 1 to force Screen-space coordinates if markers look misplaced on 4K/150% displays.");
        }

        private bool _on = true;
        private KeyCode _key = KeyCode.F8;

        // ---------------- il2cpp name helpers ----------------
        private static string Unesc(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('_') < 0) return s ?? "";
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '_' && i + 4 < s.Length)
                {
                    int v;
                    if (int.TryParse(s.Substring(i + 1, 4), System.Globalization.NumberStyles.HexNumber, null, out v))
                    {
                        sb.Append((char)v); i += 4; continue;
                    }
                }
                sb.Append(s[i]);
            }
            return sb.ToString();
        }

        private static readonly string TriggerCls = Unesc("_2006_2057");
        private static readonly string FObjNum = Unesc("_2000_2006_205B");
        private static readonly string FDone = Unesc("_2000_2007_00A0");

        private int _offObjNum = -1;
        private int _offDone = -1;

        // ---------------- runtime state ----------------
        private class TriggerInfo
        {
            public Transform tr;
            public int objNum;
            public bool done;
        }

        private Transform _playerTr;
        private Camera _cam;
        private readonly List<Transform> _enemies = new List<Transform>();
        private readonly List<TriggerInfo> _triggers = new List<TriggerInfo>();
        private readonly List<Transform> _faces = new List<Transform>();
        private readonly List<string> _checkedCls = new List<string>();
        private string _faceClsName = null;
        private float _nextScan;
        private float _nextObjective;
        private bool _scanNeeded = true;
        private int _lastHandle = -99999;
        private bool _scanLogged;

        private string _taskLine = "";
        private string _enemyLabel = "";
        private int _enemyLabelDist = -1;
        private float _dpiK = 1f;
        private bool _dpiReady;

        private int _curIdx = -1;
        private int _curPos = 0;
        private int _curCount = 0;
        private string _curText = "";
        private readonly List<Vector3> _targets = new List<Vector3>();

        private static ManualLogSource L { get { return RadarPlugin.L; } }

        // ---------------- unity messages ----------------
        public void Start()
        {
            try
            {
                _on = CfgEnabled != null ? CfgEnabled.Value : true;
                try { _key = (KeyCode)Enum.Parse(typeof(KeyCode), CfgKey != null ? CfgKey.Value : "F8", true); } catch { _key = KeyCode.F8; }
            }
            catch (Exception ex) { L.LogError("[Radar] Start: " + ex); }
        }

        public void Update()
        {
            try
            {
                if (UnityEngine.Input.GetKeyDown(_key))
                {
                    _on = !_on;
                    if (CfgEnabled != null) { CfgEnabled.Value = _on; RadarPlugin.Cfg.Save(); }
                    L.LogInfo("[Radar] toggled " + (_on ? "ON" : "OFF"));
                }
                int h = 0;
                try { h = SceneManager.GetActiveScene().handle; } catch { h = -1; }
                if (h != _lastHandle)
                {
                    _lastHandle = h;
                    _nextScan = 0f;
                    _scanNeeded = true;
                    _playerTr = null; _cam = null;
                    _enemies.Clear(); _triggers.Clear(); _faces.Clear();
                    _scanLogged = false;
                }
                if (_scanNeeded && Time.unscaledTime >= _nextScan)
                {
                    Scan();
                }
                else if ((_playerTr == null || _cam == null) && Time.unscaledTime >= _nextScan)
                {
                    // e.g. the player object was destroyed/re-created inside the same scene: rebuild the cache.
                    _scanNeeded = true;
                }
                if (Time.unscaledTime >= _nextObjective)
                {
                    _nextObjective = Time.unscaledTime + 0.25f;
                    UpdateObjective();
                    // a face was destroyed (shot) or collected: rescan so its marker disappears
                    for (int i = 0; i < _faces.Count; i++) { if (_faces[i] == null) { _scanNeeded = true; break; } }
                }
            }
            catch (Exception ex)
            {
                L.LogError("[Radar] Update: " + ex);
            }
        }

        // ---------------- scanning ----------------
        private void Scan()
        {
            // player
            if (_playerTr == null)
            {
                try
                {
                    var agents = UnityEngine.Object.FindObjectsOfType<Agent>(true);
                    if (agents != null && agents.Length > 0)
                    {
                        for (int i = 0; i < agents.Length; i++)
                        {
                            var a = agents[i];
                            if (a != null && a.gameObject.activeInHierarchy) { _playerTr = a.transform; break; }
                        }
                    }
                }
                catch (Exception ex) { L.LogWarning("[Radar] find Agent: " + ex.Message); }
            }
            try { _cam = Camera.main; } catch { _cam = null; }
            if (_cam == null)
            {
                try
                {
                    var cams = UnityEngine.Object.FindObjectsOfType<Camera>(true);
                    for (int i = 0; i < cams.Length; i++)
                    {
                        var c = cams[i];
                        if (c != null && c.enabled && c.gameObject.activeInHierarchy) { _cam = c; break; }
                    }
                }
                catch { }
            }

            // enemies
            _enemies.Clear();
            try
            {
                var trs = UnityEngine.Object.FindObjectsOfType<Transform>(true);
                for (int i = 0; i < trs.Length; i++)
                {
                    var t = trs[i];
                    if (t == null) continue;
                    string n = t.name;
                    if (n == null) continue;
                    if (!n.StartsWith("Enemy (", StringComparison.Ordinal)) continue;
                    if (!t.gameObject.activeInHierarchy) continue;
                    _enemies.Add(t);
                }
            }
            catch (Exception ex) { L.LogWarning("[Radar] scan enemies: " + ex.Message); }

            // objective triggers + hidden faces (one MonoBehaviour pass for both)
            _triggers.Clear();
            _faces.Clear();
            try
            {
                var mbs = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>(true);
                for (int i = 0; i < mbs.Length; i++)
                {
                    var mb = mbs[i];
                    if (mb == null) continue;
                    IntPtr k = mb.ObjectClass;
                    string cn = "";
                    try { cn = IL2CPP.il2cpp_class_get_name_(k) ?? ""; } catch { continue; }
                    if (cn == TriggerCls)
                    {
                        if (_offObjNum < 0)
                        {
                            var f1 = IL2CPP.il2cpp_class_get_field_from_name(k, FObjNum);
                            if (f1 != IntPtr.Zero) _offObjNum = (int)IL2CPP.il2cpp_field_get_offset(f1);
                            var f2 = IL2CPP.il2cpp_class_get_field_from_name(k, FDone);
                            if (f2 != IntPtr.Zero) _offDone = (int)IL2CPP.il2cpp_field_get_offset(f2);
                            if (_offObjNum < 0) _offObjNum = 0x40;
                            if (_offDone < 0) _offDone = 0x54;
                            L.LogInfo("[Radar] trigger fields: objNum@0x" + _offObjNum.ToString("X") + " done@0x" + _offDone.ToString("X"));
                        }
                        var ti = new TriggerInfo();
                        ti.tr = mb.transform;
                        unsafe
                        {
                            byte* p = (byte*)mb.Pointer;
                            ti.objNum = *(int*)(p + _offObjNum);
                            ti.done = *(byte*)(p + _offDone) != 0;
                        }
                        _triggers.Add(ti);
                    }
                    // Hidden Face collectible: the class name is an obfuscated (whitespace) string, so identify it
                    // by its method FaceDestroy(EventProperties) instead of by name; cache the class name once found.
                    if (_faceClsName == null && cn.Length > 0 && !_checkedCls.Contains(cn))
                    {
                        _checkedCls.Add(cn);
                        if (ClassHasMethod(k, "FaceDestroy"))
                        {
                            _faceClsName = cn;
                            L.LogInfo("[Radar] face class detected by method FaceDestroy (name length " + cn.Length + ")");
                        }
                    }
                    if (_faceClsName != null && cn == _faceClsName) _faces.Add(mb.transform);
                }
            }
            catch (Exception ex) { L.LogWarning("[Radar] scan triggers/faces: " + ex.Message); }

            if (!_scanLogged && (_enemies.Count > 0 || _triggers.Count > 0 || _playerTr != null))
            {
                _scanLogged = true;
                var sb = new StringBuilder();
                sb.Append("[Radar] scan: player=" + (_playerTr != null ? _playerTr.name : "null") + " cam=" + (_cam != null ? _cam.name : "null"));
                sb.Append(" enemies=" + _enemies.Count + " triggers=" + _triggers.Count + " faces=" + _faces.Count + " faceCls=" + (_faceClsName == null ? "null" : "found"));
                for (int i = 0; i < _triggers.Count; i++)
                {
                    var ti = _triggers[i];
                    var pos = ti.tr.position;
                    sb.Append(" | trig#obj=" + ti.objNum + " done=" + (ti.done ? 1 : 0) + " pos=(" + pos.x.ToString("F1") + "," + pos.y.ToString("F1") + "," + pos.z.ToString("F1") + ") act=" + (ti.tr.gameObject.activeInHierarchy ? 1 : 0));
                }
                for (int i = 0; i < _faces.Count; i++)
                {
                    var fp = _faces[i].position;
                    sb.Append(" | face pos=(" + fp.x.ToString("F1") + "," + fp.y.ToString("F1") + "," + fp.z.ToString("F1") + ") act=" + (_faces[i].gameObject.activeInHierarchy ? 1 : 0));
                }
                L.LogInfo(sb.ToString());
            }

            // Full scene scan is expensive (thousands of objects): only repeat it while something essential is still missing.
            _scanNeeded = _playerTr == null || _cam == null || _triggers.Count == 0;
            _nextScan = Time.unscaledTime + 1.0f;
        }

        private static bool ClassHasMethod(IntPtr klass, string name)
        {
            try
            {
                IntPtr iter = IntPtr.Zero;
                while (true)
                {
                    IntPtr m = IL2CPP.il2cpp_class_get_methods(klass, ref iter);
                    if (m == IntPtr.Zero) break;
                    string mn = IL2CPP.il2cpp_method_get_name_(m) ?? "";
                    if (mn == name) return true;
                }
            }
            catch { }
            return false;
        }

        // ---------------- objective logic ----------------
        private void UpdateObjective()
        {
            _curIdx = -1; _curPos = 0; _curCount = 0; _curText = ""; _taskLine = "";
            Mission ms = null;
            try { ms = MonoBehaviourPublicBoGaObDoTiInBoLi1CaUnique.prop_Mission_0; } catch { }
            if (ms == null) return;
            Il2CppSystem.Collections.Generic.List<Objective> os = null;
            try { os = ms.ObjectiveSet; } catch { }
            if (os == null) return;
            int ad = ms.ActiveDifficulty;
            int n = os.Count;
            int activeCount = 0;
            for (int i = 0; i < n; i++)
            {
                var o = os[i];
                if (o == null) continue;
                if (o.Difficulty > ad) continue;
                activeCount++;
            }
            _curCount = activeCount;
            int pos = 0;
            for (int i = 0; i < n; i++)
            {
                var o = os[i];
                if (o == null) continue;
                if (o.Difficulty > ad) continue;
                pos++;
                if (o.Accomplished || o.Failed) continue;
                if (o.OnlyIfAllOthersAccomplished)
                {
                    bool othersAll = true;
                    for (int j = 0; j < n; j++)
                    {
                        if (j == i) continue;
                        var oj = os[j];
                        if (oj == null) continue;
                        if (oj.Difficulty > ad) continue;
                        if (!oj.Accomplished) { othersAll = false; break; }
                    }
                    if (!othersAll) continue;
                }
                _curIdx = i;
                _curPos = pos;
                try { _curText = o.ObjectiveText ?? ""; } catch { _curText = ""; }
                break;
            }
            if (_curIdx >= 0) _taskLine = "TASK " + _curPos + "/" + _curCount + ": " + _curText;
            else if (_curCount > 0) _taskLine = "ALL TASKS COMPLETE";
            else _taskLine = "";
            if (_curIdx != _lastCurLogged || activeCount != _lastActiveLogged)
            {
                _lastCurLogged = _curIdx; _lastActiveLogged = activeCount;
                L.LogInfo("[Radar] current objective: idx=" + _curIdx + " pos=" + _curPos + "/" + _curCount + " text='" + _curText + "' activeDifficulty=" + ad);
            }
        }

        private int _lastCurLogged = -99;
        private int _lastActiveLogged = -1;

        // ---------------- GUI ----------------
        private GUIStyle _style;
        private GUIStyle _styleBold;
        private int _guiErrCount;
        private float _k = 1f;
        private float _cw, _ch;
        private bool _guiLoggedOnce;

        private void EnsureGui()
        {
            if (_style != null) return;
            _style = new GUIStyle(GUI.skin.label);
            _style.fontSize = 20;
            _style.normal.textColor = Color.white;
            _styleBold = new GUIStyle(GUI.skin.label);
            _styleBold.fontSize = 26;
            _styleBold.fontStyle = FontStyle.Bold;
            _styleBold.normal.textColor = Color.white;
        }

        private void DrawBox(float x, float y, float w, float h, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void DrawDisc(float cx, float cy, float radius, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            for (float dy = -radius; dy < radius; dy += 5f)
            {
                float hw = Mathf.Sqrt(Mathf.Max(0f, radius * radius - dy * dy));
                GUI.DrawTexture(new Rect(cx - hw, cy + dy, hw * 2f, 5f), Texture2D.whiteTexture);
            }
            GUI.color = old;
        }

        private void DrawRing(float cx, float cy, float radius, Color c, int seg = 72)
        {
            var old = GUI.color;
            GUI.color = c;
            for (int i = 0; i < seg; i++)
            {
                float a = (float)(i * 2.0 * Math.PI / seg);
                float x = cx + Mathf.Cos(a) * radius;
                float y = cy + Mathf.Sin(a) * radius;
                GUI.DrawTexture(new Rect(x - 2.5f, y - 2.5f, 5f, 5f), Texture2D.whiteTexture);
            }
            GUI.color = old;
        }

        private void DrawText(Rect r, string s, Color c, GUIStyle st)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.Label(r, s, st);
            GUI.color = old;
        }

        public void OnGUI()
        {
            try
            {
                if (!_on) return;
                if (_playerTr == null || _cam == null) return;
                var ev = Event.current;
                if (ev != null && ev.type != EventType.Repaint) return;   // IMGUI calls OnGUI for Layout/input events too; only Repaint draws.
                EnsureGui();
                Vector3 ppos = _playerTr.position;
                // The game reports Screen.width/height in physical pixels (e.g. 3840x2160 on a 2560x1440 display at 150% DPI),
                // while the real IMGUI canvas is in logical pixels (2560x1440). Convert with the system DPI scale.
                if (!_dpiReady)
                {
                    _dpiReady = true;
                    try
                    {
                        uint dpi = GetDpiForSystem();
                        if (dpi >= 96 && dpi <= 480) _dpiK = 96f / dpi;
                    }
                    catch { _dpiK = 1f; }
                }
                _k = _kAuto ? _dpiK : 1f;
                if (CfgScale != null && CfgScale.Value > 0.05f) _k = CfgScale.Value;
                _cw = Screen.width * _k;
                _ch = Screen.height * _k;
                float sw = _cw, sh = _ch;

                // --- nearest enemy ---
                bool hasEnemy = false;
                Vector3 enemyPos = Vector3.zero;
                float enemyDist = float.MaxValue;
                for (int i = 0; i < _enemies.Count; i++)
                {
                    var e = _enemies[i];
                    if (e == null) continue;
                    float d = Vector3.Distance(ppos, e.position);
                    if (d < enemyDist) { enemyDist = d; enemyPos = e.position; hasEnemy = true; }
                }

                // --- current objective text (top-left) ---
                if (_taskLine.Length > 0)
                {
                    DrawText(new Rect(20, 14, 1400, 34), _taskLine, _curIdx >= 0 ? new Color(1f, 0.85f, 0.2f, 1f) : new Color(0.5f, 1f, 0.5f, 1f), _styleBold);
                }

                // --- objective targets ---
                if (CfgObjectives == null || CfgObjectives.Value)
                {
                    _targets.Clear();
                    for (int i = 0; i < _triggers.Count; i++)
                    {
                        var t = _triggers[i];
                        if (t.tr == null) continue;
                        if (t.objNum != _curIdx) continue;
                        if (t.done) continue;
                        if (!t.tr.gameObject.activeInHierarchy) continue;
                        _targets.Add(t.tr.position);
                    }
                    for (int i = 0; i < _targets.Count; i++)
                    {
                        float d = Vector3.Distance(ppos, _targets[i]);
                        DrawMarker(_targets[i], new Color(1f, 0.83f, 0.1f, 1f), Mathf.RoundToInt(d) + "m", 20f);
                    }
                }

                // --- hidden Face collectibles (purple mask, unlocks a contract when destroyed) ---
                if (CfgSecrets == null || CfgSecrets.Value)
                {
                    for (int i = 0; i < _faces.Count; i++)
                    {
                        var f = _faces[i];
                        if (f == null) continue;
                        if (!f.gameObject.activeInHierarchy) continue;
                        float fd = Vector3.Distance(ppos, f.position);
                        DrawMarker(f.position, new Color(0.85f, 0.4f, 1f, 1f), "FACE " + Mathf.RoundToInt(fd) + "m", 18f);
                    }
                }

                // --- nearest enemy marker ---
                if (hasEnemy && (CfgEnemies == null || CfgEnemies.Value))
                {
                    int ed = Mathf.RoundToInt(enemyDist);
                    if (ed != _enemyLabelDist) { _enemyLabelDist = ed; _enemyLabel = "ENEMY " + ed + "m"; }
                    DrawMarker(enemyPos, new Color(1f, 0.25f, 0.2f, 1f), _enemyLabel, 18f);
                }

                // --- radar circle ---
                if (CfgCircle != null && CfgCircle.Value)
                {
                    DrawRadarCircle(ppos, hasEnemy ? enemyPos : Vector3.zero, hasEnemy);
                }

                if (!_guiLoggedOnce)
                {
                    _guiLoggedOnce = true;
                    L.LogInfo("[Radar] OnGUI first: screen=" + sw + "x" + sh + " guiCanvas=" + _cw.ToString("F0") + "x" + _ch.ToString("F0") + " k=" + _k.ToString("F3") + " targets=" + _targets.Count + " hasEnemy=" + hasEnemy + " dist=" + enemyDist.ToString("F1") + " curIdx=" + _curIdx);
                }
            }
            catch (Exception ex)
            {
                _guiErrCount++;
                if (_guiErrCount <= 3) L.LogError("[Radar] OnGUI: " + ex);
            }
        }

        private void DrawMarker(Vector3 world, Color col, string label, float size)
        {
            var cam = _cam;
            Vector3 sp = cam.WorldToScreenPoint(world);
            float sw = _cw, sh = _ch;
            float scrH = Screen.height;
            float gx = sp.x * _k;
            float gy = (scrH - sp.y) * _k;
            bool onScreen = sp.z > 0.05f && gx >= 0f && gx <= sw && gy >= 0f && gy <= sh;
            if (onScreen)
            {
                DrawBox(gx - size * 0.5f, gy - size * 0.5f, size, size, col);
                DrawText(new Rect(gx + size * 0.5f + 4f, gy - 10f, 220f, 22f), label, col, _style);
            }
            else
            {
                Vector3 lp = cam.transform.InverseTransformPoint(world);
                float ang = Mathf.Atan2(lp.x, lp.z);
                float R = Mathf.Min(sw, sh) * 0.36f;
                float px = sw * 0.5f + Mathf.Sin(ang) * R;
                float py = sh * 0.5f - Mathf.Cos(ang) * R;
                DrawBox(px - 7f, py - 7f, 14f, 14f, col);
                DrawText(new Rect(px + 10f, py - 10f, 220f, 22f), label, col, _style);
            }
        }

        private void DrawRadarCircle(Vector3 ppos, Vector3 enemyPos, bool hasEnemy)
        {
            float sw = _cw, sh = _ch;
            float radius = 110f;
            float cx = sw - radius - 28f;
            float cy = sh - radius - 28f;

            // background disc + ring
            DrawDisc(cx, cy, radius, new Color(0f, 0f, 0f, 0.35f));
            DrawRing(cx, cy, radius, new Color(1f, 1f, 1f, 0.8f), 80);

            Vector3 f = _cam.transform.forward; f.y = 0f;
            if (f.sqrMagnitude < 0.0001f) f = Vector3.forward;
            f.Normalize();
            Vector3 r = new Vector3(f.z, 0f, -f.x);   // right of forward

            float range = (CfgRange != null && CfgRange.Value > 1f) ? CfgRange.Value : 60f;
            float k = radius / range;

            // objective dots
            for (int i = 0; i < _targets.Count; i++)
            {
                Vector3 rel = _targets[i] - ppos;
                float lx = rel.x * r.x + rel.z * r.z;
                float lz = rel.x * f.x + rel.z * f.z;
                float dx = lx * k, dy = -lz * k;
                float len = Mathf.Sqrt(dx * dx + dy * dy);
                if (len > radius - 7f) { dx *= (radius - 7f) / len; dy *= (radius - 7f) / len; }
                DrawBox(cx + dx - 5f, cy + dy - 5f, 10f, 10f, new Color(1f, 0.83f, 0.1f, 1f));
            }

            // hidden face dots (purple)
            for (int i = 0; i < _faces.Count; i++)
            {
                var ft = _faces[i];
                if (ft == null) continue;
                Vector3 rel = ft.position - ppos;
                float lx = rel.x * r.x + rel.z * r.z;
                float lz = rel.x * f.x + rel.z * f.z;
                float dx = lx * k, dy = -lz * k;
                float len = Mathf.Sqrt(dx * dx + dy * dy);
                if (len > radius - 7f) { dx *= (radius - 7f) / len; dy *= (radius - 7f) / len; }
                DrawBox(cx + dx - 6f, cy + dy - 6f, 12f, 12f, new Color(0.85f, 0.4f, 1f, 1f));
            }

            // nearest enemy dot
            if (hasEnemy)
            {
                Vector3 rel = enemyPos - ppos;
                float lx = rel.x * r.x + rel.z * r.z;
                float lz = rel.x * f.x + rel.z * f.z;
                float dx = lx * k, dy = -lz * k;
                float len = Mathf.Sqrt(dx * dx + dy * dy);
                if (len > radius - 7f) { dx *= (radius - 7f) / len; dy *= (radius - 7f) / len; }
                DrawBox(cx + dx - 6f, cy + dy - 6f, 12f, 12f, new Color(1f, 0.25f, 0.2f, 1f));
            }

            // player dot at center (white)
            DrawBox(cx - 4f, cy - 4f, 8f, 8f, new Color(1f, 1f, 1f, 1f));
        }
    }
}