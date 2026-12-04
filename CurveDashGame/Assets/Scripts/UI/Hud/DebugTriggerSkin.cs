using UnityEngine;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// The SRDebugger entry trigger (<c>SRDebugger/Trigger/.../SR_TapButton</c>) has no sprite in this project, so it
    /// drew as an opaque white square over the top-left of every screen. Make its graphics invisible: the tap area
    /// stays, so the debugger can still be opened by tapping that corner.
    /// </summary>
    public class DebugTriggerSkin : MonoBehaviour
    {
        const string ButtonName = "SR_TapButton";
        float _until;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            var go = new GameObject("[DebugTriggerSkin]");
            DontDestroyOnLoad(go);
            go.AddComponent<DebugTriggerSkin>();
        }

        void Start() => _until = Time.unscaledTime + 10f; // the trigger is created lazily after startup

        void Update()
        {
            var button = GameObject.Find(ButtonName);
            if (button != null)
            {
                foreach (var g in button.GetComponentsInChildren<Graphic>(true))
                {
                    var img = g as Image;
                    if (img != null && img.sprite != null) continue; // a real sprite: leave it alone
                    g.color = Color.clear; // alpha 0 still receives taps
                }
                Destroy(gameObject);
                return;
            }
            if (Time.unscaledTime > _until) Destroy(gameObject);
        }
    }
}
