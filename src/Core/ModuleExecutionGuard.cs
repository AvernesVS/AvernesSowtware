using System;
using System.Collections.Generic;
using GTA;

namespace AvernesTreiner.Core
{
    /// <summary>
    /// Contains failures at module boundaries and throttles repeated diagnostics.
    /// All calls are expected to run on the ScriptHookVDotNet script thread.
    /// </summary>
    public static class ModuleExecutionGuard
    {
        private sealed class ErrorState
        {
            public int LastReportedAt;
            public int Suppressed;
        }

        private static readonly Dictionary<string, ErrorState> States =
            new Dictionary<string, ErrorState>(StringComparer.OrdinalIgnoreCase);

        public static bool TryRun(string scope, Action action)
        {
            if (action == null) return true;
            try
            {
                action();
                return true;
            }
            catch (Exception ex)
            {
                Report(scope, ex);
                return false;
            }
        }

        public static void Report(string scope, Exception exception)
        {
            if (exception == null) return;
            string key = string.IsNullOrEmpty(scope) ? "Unknown" : scope;
            ErrorState state;
            if (!States.TryGetValue(key, out state))
            {
                state = new ErrorState();
                States.Add(key, state);
            }

            int now;
            try { now = Game.GameTime; }
            catch { now = Environment.TickCount; }

            if (state.LastReportedAt != 0 && now >= state.LastReportedAt &&
                now - state.LastReportedAt < 5000)
            {
                state.Suppressed++;
                return;
            }

            if (state.Suppressed > 0)
            {
                try
                {
                    DiagnosticsManager.LogWarning(key,
                        "Suppressed " + state.Suppressed + " repeated exception(s) during the last reporting interval.");
                }
                catch { }
            }
            state.Suppressed = 0;
            state.LastReportedAt = now == 0 ? 1 : now;
            try { DiagnosticsManager.LogException(key, exception); }
            catch { }
        }

        public static void Reset()
        {
            States.Clear();
        }
    }
}
