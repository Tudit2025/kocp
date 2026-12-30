using System;

namespace Kocp.MatchFlow
{
    /// <summary>Application lifecycle only. Loader tickets reject late asynchronous completions.</summary>
    public sealed class GameFlowController : IDisposable
    {
        IMatchScope scope;
        long ticket;
        public ApplicationPhase Phase { get; private set; } = ApplicationPhase.Frontend;
        public string LastError { get; private set; }
        public MatchSession Session => scope?.Session;
        public MatchSnapshot Results { get; private set; }

        public long BeginLoading()
        {
            if (Phase != ApplicationPhase.Frontend && Phase != ApplicationPhase.Results)
                throw new InvalidOperationException("A match can only be loaded from frontend or results.");
            Release(); Results = null; LastError = null;
            Phase = ApplicationPhase.Loading; return ++ticket;
        }
        /// <summary>Transfers ownership of a new scope, including on rejected/failed completion.</summary>
        public bool CompleteLoading(long operation, IMatchScope loaded)
        {
            if (loaded == null) throw new ArgumentNullException(nameof(loaded));
            if (ReferenceEquals(loaded, scope)) return false;
            if (Phase != ApplicationPhase.Loading || operation != ticket) { loaded.Dispose(); return false; }
            try
            {
                if (loaded.Session == null || !loaded.Session.Start()) throw new InvalidOperationException("Scene readiness has not supplied a complete ready roster.");
                scope = loaded; Phase = ApplicationPhase.Running; return true;
            }
            catch (Exception error)
            {
                try { loaded.Dispose(); }
                finally { LastError = error.Message; Phase = ApplicationPhase.Frontend; }
                throw;
            }
        }
        public bool FailLoading(long operation, string error)
        {
            if (Phase != ApplicationPhase.Loading || operation != ticket) return false;
            LastError = error ?? "Loading failed."; Phase = ApplicationPhase.Frontend; return true;
        }
        public void Synchronize()
        {
            if (Phase == ApplicationPhase.Running && Session.Phase == MatchPhase.Finished)
            { Results = Session.Result; Phase = ApplicationPhase.Results; }
        }
        public long BeginLeaving()
        {
            if (Phase == ApplicationPhase.Disposed || Phase == ApplicationPhase.Leaving)
                throw new InvalidOperationException("No live application transition is available.");
            Phase = ApplicationPhase.Leaving; ++ticket;
            Release(); return ticket;
        }
        public bool CompleteLeaving(long operation)
        {
            if (Phase != ApplicationPhase.Leaving || operation != ticket) return false;
            Results = null; Phase = ApplicationPhase.Frontend; return true;
        }
        public void Dispose()
        {
            if (Phase == ApplicationPhase.Disposed) return;
            ++ticket; Phase = ApplicationPhase.Disposed; Release(); Results = null;
        }
        void Release() { var old = scope; scope = null; old?.Dispose(); }
    }
}
