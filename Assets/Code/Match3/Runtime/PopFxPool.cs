using System.Collections.Generic;
using UnityEngine;

namespace Code.Gameplay
{
    // Bursts cannot ride on the piece that spawned them: a popped sprite is recycled the moment its
    // tween ends, which is shorter than the debris takes to fall. So they live here, pooled per
    // prefab rather than per colour, which keeps the pool ignorant of the board's palette.
    //
    // The pool also owns the emission numbers. The authored effects are scene-scale - 65 units per
    // second, one-second lifetimes, sizes up to ten world units, a continuous rate over half a
    // second - and no single scale multiplier turns that into crumbs from one cell. Only the material
    // and the mesh are worth keeping, so everything that decides how big, how many and how long gets
    // written onto the instance from a PopFxProfile, in cells.
    public sealed class PopFxPool : MonoBehaviour
    {
        [SerializeField] private Transform _parent;

        [Tooltip("Instances kept ready per effect. Enough that a whole match can pop at once.")]
        [SerializeField] private int _prewarmPerEffect = 8;

        [Tooltip("Shifts the burst towards the camera, which looks down +z.")]
        [SerializeField] private float _depthOffset = -1f;

        [Tooltip("Pieces sort at 1..height. Anything at 0 draws behind the whole board.")]
        [SerializeField] private int _sortingOrder = 50;

        private readonly Dictionary<ParticleSystem, Stack<ParticleSystem>> _idle =
            new Dictionary<ParticleSystem, Stack<ParticleSystem>>();

        private readonly List<Playing> _playing = new List<Playing>();
        private readonly ParticleSystem.Burst[] _burst = new ParticleSystem.Burst[1];

        private AnimationCurve _shrink;
        private Gradient _fadeOut;
        private float _cellSize = 1f;

        public int PlayingCount => _playing.Count;

        public int Created { get; private set; }

        public int PrewarmPerEffect => _prewarmPerEffect;

        // Shaping is baked into the instance, so a change of scale invalidates everything built so
        // far. Called once per board build, which is not a moment worth optimising.
        public void Configure(float cellSize)
        {
            _cellSize = Mathf.Max(0.0001f, cellSize);
            Discard();
        }

        // Idempotent, because the board is rebuilt on every round and the catalog hands over the
        // same handful of effects each time.
        public void Prewarm(ParticleSystem effect, PopFxProfile profile)
        {
            if (effect == null)
            {
                return;
            }

            Stack<ParticleSystem> idle = IdleFor(effect);

            while (idle.Count < _prewarmPerEffect)
            {
                idle.Push(Create(effect, profile));
            }
        }

        // The profile travels with the call rather than being looked up, so the caller decides
        // whether this is a normal clear or a detonation. One effect asset belongs to one profile.
        public void Play(ParticleSystem effect, Vector3 worldPosition, PopFxProfile profile)
        {
            if (effect == null)
            {
                return;
            }

            Stack<ParticleSystem> idle = IdleFor(effect);
            ParticleSystem instance = idle.Count > 0 ? idle.Pop() : Create(effect, profile);

            worldPosition.z += _depthOffset;
            Transform xf = instance.transform;
            xf.position = worldPosition;

            // A whole-burst spin, so two clears in adjacent cells do not throw identical fragments
            // in identical directions. Per-particle variance is the min/max pairs in the profile.
            xf.rotation = Quaternion.Euler(0f, 0f, Random.value * 360f);

            instance.gameObject.SetActive(true);
            instance.Clear(true);
            instance.Play(true);

            _playing.Add(new Playing(effect, instance, profile.LifetimeMax + 0.05f));
        }

        // Counted down rather than asked of the system. ParticleSystem.IsAlive reports true for an
        // instance holding no particles at all, so trusting it leaks every instance it is wrong
        // about; the profile's own longest lifetime is the one answer that cannot drift.
        public void Tick(float deltaTime)
        {
            for (int i = _playing.Count - 1; i >= 0; i--)
            {
                Playing entry = _playing[i];
                entry.Remaining -= deltaTime;

                if (entry.Remaining > 0f && entry.Instance != null)
                {
                    _playing[i] = entry;
                    continue;
                }

                Recycle(i);
            }
        }

        public void StopAll()
        {
            for (int i = _playing.Count - 1; i >= 0; i--)
            {
                Recycle(i);
            }
        }

        private void Awake()
        {
            if (_parent == null)
            {
                _parent = transform;
            }
        }

        // Ticked rather than driven by OnParticleSystemStopped, for the same reason arrivals are
        // polled: a callback that can be swallowed by a Clear or a Stop leaks the instance forever.
        private void Update() => Tick(Time.deltaTime);

        private void Recycle(int index)
        {
            Playing entry = _playing[index];
            _playing.RemoveAt(index);

            if (entry.Instance == null)
            {
                return;
            }

            entry.Instance.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            entry.Instance.gameObject.SetActive(false);
            IdleFor(entry.Effect).Push(entry.Instance);
        }

        private Stack<ParticleSystem> IdleFor(ParticleSystem effect)
        {
            if (!_idle.TryGetValue(effect, out Stack<ParticleSystem> idle))
            {
                idle = new Stack<ParticleSystem>();
                _idle[effect] = idle;
            }

            return idle;
        }

        private ParticleSystem Create(ParticleSystem effect, PopFxProfile profile)
        {
            ParticleSystem instance = Instantiate(effect, _parent);
            instance.gameObject.SetActive(false);
            instance.transform.localScale = Vector3.one;

            ParticleSystem[] systems = instance.GetComponentsInChildren<ParticleSystem>(true);
            int total = Mathf.Max(0, profile.Count);

            for (int i = 0; i < systems.Length; i++)
            {
                // Exact split, remainder handed to the first systems rather than rounded up on all of
                // them: an effect built from four emitters would otherwise turn a count of six into
                // eight, and the number in the Inspector has to be the number that comes out.
                int share = total / systems.Length + (i < total % systems.Length ? 1 : 0);
                Shape(systems[i], profile, share);
            }

            foreach (ParticleSystemRenderer renderer in instance.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                renderer.sortingOrder = _sortingOrder;
            }

            Created++;
            return instance;
        }

        private void Shape(ParticleSystem system, PopFxProfile profile, int count)
        {
            // Hierarchy scaling with a scale of one everywhere: the numbers below are then world
            // units, which is the only way "half a cell" means half a cell.
            system.transform.localScale = Vector3.one;

            ParticleSystem.MainModule main = system.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.simulationSpeed = 1f;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = Mathf.Max(0.05f, profile.LifetimeMax);
            main.startDelay = 0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(profile.LifetimeMin, profile.LifetimeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(profile.SpeedMin * _cellSize, profile.SpeedMax * _cellSize);
            main.startSize = new ParticleSystem.MinMaxCurve(profile.SizeMin * _cellSize, profile.SizeMax * _cellSize);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = new ParticleSystem.MinMaxCurve(GravityModifier(profile.Gravity));
            main.maxParticles = Mathf.Max(0, count);

            // One burst at t=0 rather than a rate over the emitter's length: a match is an instant,
            // so the crumbs all leave at once and the cell is clear again a third of a second later.
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = 0f;
            _burst[0] = new ParticleSystem.Burst(0f, (short)count);
            emission.SetBursts(_burst);

            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = Mathf.Max(0.0001f, profile.StartRadiusCells * _cellSize);
            shape.radiusThickness = 1f;
            shape.arc = 360f;
            shape.alignToDirection = false;
            shape.position = Vector3.zero;
            shape.rotation = Vector3.zero;
            shape.scale = Vector3.one;

            ParticleSystem.RotationOverLifetimeModule spin = system.rotationOverLifetime;
            spin.enabled = profile.SpinTurnsPerSecond > 0f;
            spin.separateAxes = false;
            float radiansPerSecond = profile.SpinTurnsPerSecond * 2f * Mathf.PI;
            spin.z = new ParticleSystem.MinMaxCurve(-radiansPerSecond, radiansPerSecond);

            // Crumbs, not smoke. They shrink and fade over the whole (short) lifetime, so nothing is
            // left hanging in a cell that a falling piece has already dropped through.
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, Shrink());

            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(FadeOut());

            // Whatever else the asset was doing at scene scale is not wanted at cell scale.
            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled = false;

            ParticleSystem.TrailModule trails = system.trails;
            trails.enabled = false;

            ParticleSystem.SubEmittersModule subEmitters = system.subEmitters;
            subEmitters.enabled = false;

            ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
            velocity.enabled = false;

            ParticleSystem.ForceOverLifetimeModule force = system.forceOverLifetime;
            force.enabled = false;
        }

        // gravityModifier is a multiplier on Physics.gravity, not an acceleration, so a profile value
        // of 3.5 would otherwise mean thirty-four units per second squared and fling every crumb off
        // the bottom of the board. Divided back out here so the profile can be read in cells.
        private float GravityModifier(float cellsPerSecondSquared)
        {
            float g = Mathf.Abs(Physics.gravity.y);
            return g > 0.0001f ? cellsPerSecondSquared * _cellSize / g : 0f;
        }

        // Built once and shared by every instance, because a curve or a gradient per system is a
        // managed allocation the board would pay for on every colour of every board.
        private AnimationCurve Shrink()
        {
            if (_shrink == null)
            {
                _shrink = new AnimationCurve(
                    new Keyframe(0f, 1f),
                    new Keyframe(0.6f, 0.7f),
                    new Keyframe(1f, 0f));
            }

            return _shrink;
        }

        private Gradient FadeOut()
        {
            if (_fadeOut == null)
            {
                _fadeOut = new Gradient();
                _fadeOut.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
            }

            return _fadeOut;
        }

        private void Discard()
        {
            StopAll();

            foreach (KeyValuePair<ParticleSystem, Stack<ParticleSystem>> entry in _idle)
            {
                while (entry.Value.Count > 0)
                {
                    ParticleSystem instance = entry.Value.Pop();
                    if (instance != null)
                    {
                        Destroy(instance.gameObject);
                    }
                }
            }

            _idle.Clear();
            Created = 0;
        }

        private void OnDestroy() => StopAll();

        private struct Playing
        {
            public readonly ParticleSystem Effect;
            public readonly ParticleSystem Instance;
            public float Remaining;

            public Playing(ParticleSystem effect, ParticleSystem instance, float remaining)
            {
                Effect = effect;
                Instance = instance;
                Remaining = remaining;
            }
        }
    }
}
