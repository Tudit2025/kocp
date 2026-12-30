using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Kocp.MatchFlow.Unity
{
    public interface IMatchParticipantBinding : IDisposable
    {
        ParticipantRegistration Registration { get; }
        bool IsReady { get; }
        void Bind(MatchFlowHost host, MatchSession session);
    }
    public interface IMatchFlowObserver
    {
        void Present(MatchSnapshot snapshot, IReadOnlyList<FlowEvent> events);
        void Clear();
    }

    /// <summary>Explicit composition root. No scene search, static singleton, combat state or transport dependency.</summary>
    [DefaultExecutionOrder(-10000)]
    public sealed class MatchFlowHost : MonoBehaviour
    {
        public TextAsset RulesDocument;
        public MonoBehaviour[] ParticipantBindings = Array.Empty<MonoBehaviour>();
        public MonoBehaviour[] Observers = Array.Empty<MonoBehaviour>();
        [Min(.1f)] public float LoadingTimeoutSeconds = 30;
        public bool BeginOnStart;
        public GameFlowController ApplicationFlow { get; private set; } = new GameFlowController();
        public MatchSession Session => ApplicationFlow.Session ?? loadingScope?.Session;
        public string Error => configurationError ?? ApplicationFlow.LastError;
        string configurationError;
        Scope loadingScope;
        long loadingTicket;
        double loadingStarted, runningStarted;
        IMatchFlowObserver[] observers = Array.Empty<IMatchFlowObserver>();
        bool pumping;

        sealed class Scope : IMatchScope
        {
            readonly List<IMatchParticipantBinding> bound = new List<IMatchParticipantBinding>();
            bool disposed;
            public MatchSession Session { get; }
            public Scope(MatchSession session) { Session = session; }
            public void Bind(IMatchParticipantBinding binding, MatchFlowHost host)
            { bound.Add(binding); binding.Bind(host, Session); }
            public bool Ready()
            {
                bool all = true;
                foreach (var binding in bound)
                { bool ready = binding.IsReady; Session.SetReady(binding.Registration.Id, ready); all &= ready; }
                return all;
            }
            public void Dispose()
            {
                if (disposed) return; disposed = true;
                // Seal commands before releasing any scene adapter; unload is not a death transaction.
                Session.Dispose();
                for (int i = bound.Count - 1; i >= 0; i--)
                    try { bound[i].Dispose(); } catch (Exception error) { Debug.LogException(error); }
                bound.Clear();
            }
        }

        void Start() { if (BeginOnStart) BeginConfigured(); }
        public bool BeginConfigured()
        {
            try
            {
                if (!RulesDocument) throw new InvalidOperationException("Assign an exported MatchFlow rules document.");
                if (ParticipantBindings == null || ParticipantBindings.Any(p => !p || !(p is IMatchParticipantBinding)))
                    throw new InvalidOperationException("Every participant must have an explicit flow binding.");
                if (Observers == null || Observers.Any(p => !p || !(p is IMatchFlowObserver)))
                    throw new InvalidOperationException("Every observer must implement IMatchFlowObserver.");
                Begin(MatchRuleDocument.Parse(RulesDocument.text).CreateRules(), ParticipantBindings.Cast<IMatchParticipantBinding>().ToArray(), Observers.Cast<IMatchFlowObserver>().ToArray());
                return true;
            }
            catch (Exception error) { configurationError = error.Message; Debug.LogException(error, this); return false; }
        }

        public void Begin(MatchRules rules, IMatchParticipantBinding[] participants, IMatchFlowObserver[] views)
        {
            if (ApplicationFlow.Phase != ApplicationPhase.Frontend && ApplicationFlow.Phase != ApplicationPhase.Results)
                throw new InvalidOperationException("Leave the current session before beginning another load.");
            if (!isActiveAndEnabled) throw new InvalidOperationException("The scene host must be active.");
            if (participants == null || participants.Any(p => p == null) || participants.Distinct().Count() != participants.Length)
                throw new ArgumentException("Invalid participant bindings.");
            if (views == null || views.Any(v => v == null)) throw new ArgumentException("Invalid observers.");
            if (!float.IsFinite(LoadingTimeoutSeconds) || LoadingTimeoutSeconds <= 0) throw new InvalidOperationException("Invalid loading timeout.");
            configurationError = null;
            var next = new Scope(new MatchSession(Guid.NewGuid().ToString("N"), rules, participants.Select(p => p.Registration)));
            try
            {
                loadingTicket = ApplicationFlow.BeginLoading(); ClearObservers(); observers = (IMatchFlowObserver[])views.Clone();
                loadingScope = next; loadingStarted = Time.unscaledTimeAsDouble;
                foreach (var binding in participants) next.Bind(binding, this);
                Publish();
            }
            catch (Exception error)
            {
                next.Dispose(); if (ReferenceEquals(loadingScope, next)) loadingScope = null;
                ApplicationFlow.FailLoading(loadingTicket, error.Message); throw;
            }
        }

        void Update()
        {
            if (loadingScope != null)
            {
                try
                {
                    if (loadingScope.Ready())
                    {
                        var ready = loadingScope; loadingScope = null;
                        if (ApplicationFlow.CompleteLoading(loadingTicket, ready)) runningStarted = Time.unscaledTimeAsDouble;
                        Publish();
                    }
                    else if (Time.unscaledTimeAsDouble - loadingStarted >= LoadingTimeoutSeconds)
                    {
                        loadingScope.Dispose(); loadingScope = null;
                        ApplicationFlow.FailLoading(loadingTicket, "Scene participant readiness timed out."); ClearObservers();
                    }
                }
                catch (Exception error)
                {
                    loadingScope?.Dispose(); loadingScope = null;
                    ApplicationFlow.FailLoading(loadingTicket, error.Message); ClearObservers(); Debug.LogException(error, this);
                }
            }
            SynchronizeTime();
        }

        /// <summary>Call before reporting facts during a frame; uses the same monotonic clock as Update.</summary>
        public void SynchronizeTime()
        {
            if (ApplicationFlow.Phase != ApplicationPhase.Running || pumping) return;
            pumping = true;
            try
            {
                Session.AdvanceTo(Math.Max(Session.ElapsedMilliseconds, (long)Math.Floor((Time.unscaledTimeAsDouble - runningStarted) * 1000)));
                ApplicationFlow.Synchronize(); Publish();
            }
            finally { pumping = false; }
        }
        void LateUpdate() { if (Session != null && ApplicationFlow.Phase != ApplicationPhase.Loading) { ApplicationFlow.Synchronize(); Publish(); } }
        public void Leave()
        {
            loadingScope?.Dispose(); loadingScope = null;
            var operation = ApplicationFlow.BeginLeaving(); ClearObservers(); ApplicationFlow.CompleteLeaving(operation);
        }
        void Publish()
        {
            var session = Session; if (session == null) return;
            var snapshot = session.Snapshot; var changes = session.DrainEvents();
            foreach (var observer in observers)
                try { observer.Present(snapshot, changes); } catch (Exception error) { Debug.LogException(error, this); }
        }
        void ClearObservers()
        {
            foreach (var observer in observers) try { observer.Clear(); } catch (Exception error) { Debug.LogException(error, this); }
            observers = Array.Empty<IMatchFlowObserver>();
        }
        void OnDisable()
        {
            loadingScope?.Dispose(); loadingScope = null; ApplicationFlow.Dispose(); ClearObservers();
        }
        void OnEnable()
        { if (ApplicationFlow.Phase == ApplicationPhase.Disposed) ApplicationFlow = new GameFlowController(); }
    }
}
