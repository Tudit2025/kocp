using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kocp.PlayerVisualHints
{
    /// <summary>Samples one source after gameplay and distributes it to independent hint views.</summary>
    [DefaultExecutionOrder(1200)]
    [DisallowMultipleComponent]
    public sealed class PlayerVisualHintSystem : MonoBehaviour
    {
        [Tooltip("Must implement IPlayerVisualStateSource. Bind can override this at runtime.")]
        public MonoBehaviour SourceComponent;
        [Tooltip("Each component must implement IPlayerVisualHint.")]
        public MonoBehaviour[] HintComponents = Array.Empty<MonoBehaviour>();
        public bool Visible = true;
        public bool AutomaticUpdate = true;
        public PlayerVisualState? CurrentState { get; private set; }

        readonly List<IPlayerVisualHint> hints = new List<IPlayerVisualHint>();
        IPlayerVisualStateSource boundSource;
        bool hasBinding;

        void Awake()
        {
            if (HintComponents == null) return;
            foreach (var component in HintComponents)
                if (component is IPlayerVisualHint hint) Register(hint);
        }

        public void Bind(IPlayerVisualStateSource source)
        {
            if (hasBinding && ReferenceEquals(source, boundSource)) return;
            Clear();
            boundSource = source;
            hasBinding = true;
        }

        public void Register(IPlayerVisualHint hint)
        {
            if (!Exists(hint)) throw new ArgumentNullException(nameof(hint));
            if (!hints.Contains(hint)) hints.Add(hint);
        }

        public void Unregister(IPlayerVisualHint hint)
        {
            if (hints.Remove(hint) && Exists(hint)) hint.Hide();
        }

        public void Tick()
        {
            var source = hasBinding ? boundSource : SourceComponent as IPlayerVisualStateSource;
            if (!isActiveAndEnabled || !Visible || !Available(source) ||
                !source.TryGetVisualState(out var state) || !state.IsValid)
            { Clear(); return; }

            CurrentState = state;
            for (int i = hints.Count - 1; i >= 0; i--)
            {
                var hint = hints[i];
                if (!Exists(hint)) { hints.RemoveAt(i); continue; }
                if (Available(hint)) hint.Present(state);
                else hint.Hide();
            }
        }

        public void Clear()
        {
            CurrentState = null;
            foreach (var hint in hints) if (Exists(hint)) hint.Hide();
        }

        static bool Exists(object value) => value != null && (!(value is UnityEngine.Object obj) || obj);
        static bool Available(object value) => Exists(value) && (!(value is Behaviour behaviour) || behaviour.isActiveAndEnabled);
        void LateUpdate() { if (AutomaticUpdate) Tick(); }
        void OnDisable() => Clear();
    }
}
