using Code.Events;
using Code.ServiceLocator;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Code.Audio
{
    // The only object in the game that plays a sound. Callers name a SoundId and the bank decides
    // which clip that is, which keeps clip references out of gameplay and UI code entirely.
    //
    // It also wires the cues that no single class owns: a click on any button anywhere, a swap, and
    // a tier of pieces clearing. All are board-wide facts rather than one screen's business, and a
    // component per button would mean every new prefab has to remember to opt in.
    [DisallowMultipleComponent]
    public sealed class AudioManager : MonoBehaviour, IService
    {
        // PlayOneShot already mixes overlapping clips on one source, so voices exist only to give
        // each play its own pitch. Four covers the overlap these sounds can reach.
        private const int VoiceCount = 4;

        private EventBus _bus;
        private SoundBank _bank;
        private AudioSource[] _voices;
        private int _nextVoice;

        public bool IsReady { get; set; }

        // A MonoBehaviour because it needs AudioSources and a destruction hook for its subscriptions,
        // added at runtime by MainContainer because it has nothing an author would set in the scene.
        // Dependencies are passed in rather than resolved from the static instance: this runs during
        // MainContainer.Awake, where "has that been registered yet" is a question with a real answer.
        public void Initialize(EventBus bus, SoundBank bank)
        {
            _bus = bus;
            _bank = bank;
            _voices = new AudioSource[VoiceCount];

            for (int i = 0; i < VoiceCount; i++)
            {
                AudioSource voice = gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false;

                // Fully 2D. The clips import as 3D, and a positioned source would pan and attenuate
                // by where the container happens to sit.
                voice.spatialBlend = 0f;
                _voices[i] = voice;
            }

            _bus.Subscribe<SwapRequested>(OnSwapRequested);
            _bus.Subscribe<MatchCleared>(OnMatchCleared);

            SceneManager.sceneLoaded += OnSceneLoaded;
            HookButtons();

            IsReady = true;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            _bus?.Unsubscribe<SwapRequested>(OnSwapRequested);
            _bus?.Unsubscribe<MatchCleared>(OnMatchCleared);
        }

        public void Play(SoundId id)
        {
            if (_bank == null || !_bank.TryGet(id, out AudioClip clip, out float volume, out float pitch))
            {
                return;
            }

            AudioSource voice = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;

            voice.pitch = pitch;
            voice.PlayOneShot(clip, volume);
        }

        // Inactive included, so the end-of-round popups are hooked while they are still hidden.
        // Public so anything that spawns UI after a scene has loaded can rescan: removing before
        // adding makes that idempotent, because a UnityEvent matches a listener on its target and
        // method rather than on the delegate instance.
        public void HookButtons()
        {
            Button[] buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].onClick.RemoveListener(PlayButtonClick);
                buttons[i].onClick.AddListener(PlayButtonClick);
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => HookButtons();

        private void PlayButtonClick() => Play(SoundId.ButtonClick);

        // Fired by input for the swaps that stick and the ones the board turns down alike, which is
        // the right line for a sound: both are two pieces moving under the finger.
        private void OnSwapRequested(SwapRequested request) => Play(SoundId.Swap);

        // One per tier, so the first clear off a swap and every cascade behind it are the same cue -
        // the player hears the chain continuing without the sound having to know what started it. A
        // tier merges every group that clears at once, which is also how the chain reads on screen:
        // two rows going at the same instant are one pop, not two on top of each other.
        private void OnMatchCleared(MatchCleared cleared) => Play(SoundId.Match);
    }
}
