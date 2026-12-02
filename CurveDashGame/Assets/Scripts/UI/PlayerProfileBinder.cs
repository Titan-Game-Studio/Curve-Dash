using System.Collections;
using TGS.Core.Social;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using Zenject;

namespace STG.CurveDash
{
    /// <summary>
    /// Drives the top-left "Player Stats" HUD identity (the "Text" name label + the "Avatar" slot) from the
    /// player's linked Google Play Games account. It reuses the existing scene elements — setting the name
    /// label and overlaying the fetched avatar picture on top of the avatar slot — and persists the values
    /// into <see cref="UserData"/> so they survive offline / across launches.
    ///
    /// Self-instantiated via Zenject (FromNewComponentOnNewGameObject) — no scene wiring required. The HUD is
    /// (re)acquired each frame until found, mirroring <see cref="BuffStatusBarUI"/>.
    /// </summary>
    public class PlayerProfileBinder : MonoBehaviour
    {
        private const string PanelName = "Player Stats";   // top-left vitals HUD panel under "Main UI"
        private const string OverlayName = "[GoogleAvatar]";

        private ISocialService _social;
        private DataManager _dataManager;

        private Text _nameLabel;
        private RawImage _avatarOverlay;   // overlay we add inside the "Avatar" slot for the Google picture
        private bool _bound;
        private Coroutine _avatarRoutine;
        private string _loadedAvatarUrl;

        [Inject]
        public void Construct(ISocialService social, DataManager dataManager)
        {
            _social = social;
            _dataManager = dataManager;
        }

        private void OnEnable()
        {
            if (_social != null) _social.OnProfileUpdated += OnProfileUpdated;
        }

        private void OnDisable()
        {
            if (_social != null) _social.OnProfileUpdated -= OnProfileUpdated;
        }

        private void LateUpdate()
        {
            // The HUD panel is a scene object that may not exist on the first frames; keep trying to bind.
            if (_bound) return;
            if (!TryBind()) return;
            _bound = true;
            Paint(); // show cached + any already-fetched profile as soon as we're bound
        }

        // Locates the HUD name label and avatar slot. Returns false until the panel exists in the scene.
        private bool TryBind()
        {
            Transform panel = null;
            foreach (var t in Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == PanelName && t.parent != null && t.parent.name == "Main UI") { panel = t; break; }
            if (panel == null) return false;

            var textT = panel.Find("Text");
            if (textT != null) _nameLabel = textT.GetComponent<Text>();

            var avatarT = panel.Find("Avatar");
            if (avatarT != null) _avatarOverlay = EnsureAvatarOverlay(avatarT);

            return _nameLabel != null || _avatarOverlay != null;
        }

        // Adds (once) a RawImage child that fills the "Avatar" slot, used to display the Google profile
        // picture on top of the existing render-texture portrait. Hidden until an avatar has loaded.
        private RawImage EnsureAvatarOverlay(Transform avatar)
        {
            var existing = avatar.Find(OverlayName);
            if (existing != null) return existing.GetComponent<RawImage>();

            var go = new GameObject(OverlayName, typeof(RectTransform), typeof(RawImage));
            var rt = (RectTransform)go.transform;
            rt.SetParent(avatar, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<RawImage>();
            img.raycastTarget = false;
            go.SetActive(false);
            return img;
        }

        // Service raised a profile change (after a successful sign-in / fetch): cache it, then repaint.
        private void OnProfileUpdated()
        {
            PersistFromService();
            if (_bound) Paint();
        }

        // Writes the service's current name/avatar into UserData (only when it actually has values).
        private void PersistFromService()
        {
            var data = _dataManager?.UserData;
            if (data == null || _social == null) return;

            bool changed = false;
            if (!string.IsNullOrEmpty(_social.PlayerName) && data.PlayerName != _social.PlayerName)
            { data.PlayerName = _social.PlayerName; changed = true; }
            if (!string.IsNullOrEmpty(_social.AvatarUrl) && data.AvatarUrl != _social.AvatarUrl)
            { data.AvatarUrl = _social.AvatarUrl; changed = true; }

            if (changed) _dataManager.SaveData();
        }

        // Paints the label + avatar, preferring the live service values, falling back to the cached UserData.
        private void Paint()
        {
            var data = _dataManager?.UserData;

            string name = !string.IsNullOrEmpty(_social?.PlayerName) ? _social.PlayerName : data?.PlayerName;
            if (_nameLabel != null && !string.IsNullOrEmpty(name)) _nameLabel.text = name;

            string url = !string.IsNullOrEmpty(_social?.AvatarUrl) ? _social.AvatarUrl : data?.AvatarUrl;
            if (_avatarOverlay != null && !string.IsNullOrEmpty(url) && url != _loadedAvatarUrl)
            {
                if (_avatarRoutine != null) StopCoroutine(_avatarRoutine);
                _avatarRoutine = StartCoroutine(DownloadAvatar(url));
            }
        }

        private IEnumerator DownloadAvatar(string url)
        {
            using (var req = UnityWebRequestTexture.GetTexture(url))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"[PlayerProfileBinder] Avatar download failed: {req.error}");
                    _avatarRoutine = null;
                    yield break;
                }

                var tex = DownloadHandlerTexture.GetContent(req);
                if (tex != null && _avatarOverlay != null)
                {
                    _avatarOverlay.texture = tex;
                    _avatarOverlay.gameObject.SetActive(true);
                    _loadedAvatarUrl = url;
                }
            }
            _avatarRoutine = null;
        }
    }
}
