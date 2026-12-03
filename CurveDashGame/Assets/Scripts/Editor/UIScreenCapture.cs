using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using STG.CurveDash.Inventory;
using UnityEngine;

namespace STG.CurveDash.EditorTools
{
    /// <summary>
    /// Saves every player-facing screen at phone portrait (1080×1920) and landscape (1920×1080) to
    /// <c>Temp/UICaptures/</c> (see Docs/UI_GUIDE.md §9). Play mode only: it starts a run if needed, switches the Game
    /// view resolution, opens each screen / modal in turn, captures it and closes it again. Offers opened for the
    /// capture are dismissed without being taken, so the save is not changed.
    /// </summary>
    public static class UIScreenCapture
    {
        public const string OutDir = "Temp/UICaptures";

        static readonly (string Name, int W, int H)[] Sizes =
        {
            ("portrait", 1080, 1920),
            ("landscape", 1920, 1080),
        };

        sealed class Shot
        {
            public string Name;
            public Action Open;
            public Action Close;
        }

        static readonly List<Action> _steps = new List<Action>();
        static int _wait;
        static int _originalSize = -1;
        static int _count;
        static EditorWindow _simulator;

        public static bool Running => _steps.Count > 0;

        [MenuItem("Curve-Dash/UI/Capture All Screens")]
        public static void CaptureAll()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("[UIScreenCapture] Enter play mode first."); return; }
            if (Running) { Debug.LogWarning("[UIScreenCapture] Already capturing."); return; }
            System.IO.Directory.CreateDirectory(OutDir);
            _count = 0;
            _originalSize = GameViewResolution.SelectedIndex();
            // The Device Simulator renders instead of the Game view while it is the active tab: switch for the capture.
            _simulator = null;
            foreach (var w in Resources.FindObjectsOfTypeAll<EditorWindow>())
                if (w.GetType().FullName == "UnityEditor.DeviceSimulation.SimulatorWindow" && w.hasFocus) _simulator = w;

            Queue(() => EnsureRun(), 30);
            foreach (var size in Sizes)
            {
                var s = size;
                Queue(() => GameViewResolution.Set(s.W, s.H), 20);
                foreach (var shot in Shots())
                {
                    var sh = shot;
                    Queue(() => sh.Open?.Invoke(), 8);
                    Queue(() => Capture($"{sh.Name}_{s.Name}"), 4);
                    Queue(() => sh.Close?.Invoke(), 4);
                }
            }
            Queue(() =>
            {
                if (_originalSize >= 0) GameViewResolution.Select(_originalSize);
                if (_simulator != null) _simulator.Focus();
                Debug.Log($"[UIScreenCapture] Saved {_count} captures to {System.IO.Path.GetFullPath(OutDir)}");
            }, 0);
            EditorApplication.update += Tick;
        }

        static IEnumerable<Shot> Shots()
        {
            var c = GameInstaller.GlobalContainer;
            yield return new Shot { Name = "01_hud" };
            yield return Screen("02_stats", () => CharacterScreen.Instance);
            yield return Screen("03_gear", () => EquipmentScreen.Instance);
            yield return Screen("04_skills", () => SkillsScreen.Instance);
            yield return Screen("05_tree", () => PassiveTreeScreen.Instance);
            yield return Screen("06_map", () => MapModsScreen.Instance);
            yield return new Shot
            {
                Name = "07_loot_pick",
                Open = () =>
                {
                    var loot = c?.TryResolve<LootOfferService>();
                    var item = loot?.RollRandomGear(10);
                    if (item != null) loot.OfferFor(item);
                },
                Close = () => c?.TryResolve<LootOfferService>()?.ClearAll(),
            };
            yield return new Shot
            {
                Name = "08_gem_pick",
                Open = () => c?.TryResolve<GemOfferService>()?.OfferFor(null),
                Close = () => c?.TryResolve<GemOfferService>()?.Clear(),
            };
            yield return new Shot
            {
                Name = "09_boon_pick",
                Open = () => c?.TryResolve<RunBoonService>()?.Request(WaveKind.Boss),
                Close = () => Invoke(c?.TryResolve<RunBoonService>(), "Close"),
            };
        }

        static Shot Screen(string name, Func<GameScreen> get) => new Shot
        {
            Name = name,
            Open = () => get().Open(),
            Close = () => get().Close(),
        };

        static void EnsureRun()
        {
            var state = GameInstaller.GlobalContainer?.TryResolve<GameStateService>();
            if (state != null && state.HasState && state.Current == GameState.Playing) return;
            GameInstaller.GlobalContainer?.TryResolve<GameSystem>()?.RestartGame();
        }

        static void Capture(string name)
        {
            ScreenCapture.CaptureScreenshot($"{OutDir}/{name}.png");
            _count++;
        }

        static void Queue(Action step, int framesAfter)
        {
            _steps.Add(step);
            for (int i = 0; i < framesAfter; i++) _steps.Add(null);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying || _steps.Count == 0)
            {
                if (_steps.Count > 0) Debug.LogWarning("[UIScreenCapture] Stopped: play mode ended.");
                _steps.Clear();
                EditorApplication.update -= Tick;
                return;
            }
            if (_wait > 0) { _wait--; return; }
            var step = _steps[0];
            _steps.RemoveAt(0);
            try { step?.Invoke(); }
            catch (Exception e) { Debug.LogError($"[UIScreenCapture] {e.Message}\n{e.StackTrace}"); }
            // Game view repaints are not every editor update: give each queued frame a little room.
            _wait = 1;
        }

        static void Invoke(object target, string method)
        {
            target?.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(target, null);
        }
    }

    /// <summary>Sets the Game view to a fixed resolution through Unity's internal GameViewSizes API.</summary>
    public static class GameViewResolution
    {
        static readonly Assembly EditorAsm = typeof(UnityEditor.Editor).Assembly;
        static readonly Type SizesType = EditorAsm.GetType("UnityEditor.GameViewSizes");
        static readonly Type SizeType = EditorAsm.GetType("UnityEditor.GameViewSize");
        static readonly Type SizeKind = EditorAsm.GetType("UnityEditor.GameViewSizeType");
        static readonly Type GameViewType = EditorAsm.GetType("UnityEditor.GameView");
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        static object Group()
        {
            var singleton = typeof(ScriptableSingleton<>).MakeGenericType(SizesType);
            var sizes = singleton.GetProperty("instance", All).GetValue(null);
            var current = SizesType.GetProperty("currentGroupType", All).GetValue(sizes);
            return SizesType.GetMethod("GetGroup", All).Invoke(sizes, new[] { current });
        }

        static EditorWindow View() => EditorWindow.GetWindow(GameViewType, false, null, false);

        public static int SelectedIndex()
        {
            try { return (int)GameViewType.GetProperty("selectedSizeIndex", All).GetValue(View()); }
            catch (Exception) { return -1; }
        }

        public static void Select(int index)
        {
            var view = View();
            var prop = GameViewType.GetProperty("selectedSizeIndex", All);
            if (prop != null && prop.CanWrite) prop.SetValue(view, index);
            else GameViewType.GetMethod("SizeSelectionCallback", All)?.Invoke(view, new object[] { index, null });
            view.Repaint();
        }

        /// <summary>Selects (adding if needed) a fixed <paramref name="w"/>×<paramref name="h"/> size.</summary>
        public static void Set(int w, int h)
        {
            View().Focus(); // make the Game view the one that renders (not the Device Simulator)
            var group = Group();
            int count = (int)group.GetType().GetMethod("GetTotalCount", All).Invoke(group, null);
            var get = group.GetType().GetMethod("GetGameViewSize", All);
            for (int i = 0; i < count; i++)
            {
                var size = get.Invoke(group, new object[] { i });
                int sw = (int)SizeType.GetProperty("width", All).GetValue(size);
                int sh = (int)SizeType.GetProperty("height", All).GetValue(size);
                int kind = Convert.ToInt32(SizeType.GetProperty("sizeType", All).GetValue(size));
                if (sw == w && sh == h && kind == 1) { Select(i); return; }
            }
            var fixedKind = Enum.ToObject(SizeKind, 1); // FixedResolution
            var custom = Activator.CreateInstance(SizeType, fixedKind, w, h, $"UI Capture {w}x{h}");
            group.GetType().GetMethod("AddCustomSize", All).Invoke(group, new[] { custom });
            Select(count);
        }
    }
}
