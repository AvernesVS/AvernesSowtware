using GTA;
using System;
using System.Collections.Generic;

namespace AvernesTreiner.Core
{
    /// <summary>
    /// Non-blocking, bounded model streaming for ScriptHookVDotNet v2.
    /// Enqueue issues REQUEST_MODEL once; Update polls IsLoaded without yielding
    /// or blocking a menu callback / script tick.
    /// </summary>
    public static class ModelStreamingService
    {
        private sealed class PendingRequest
        {
            public int Id;
            public Model Model;
            public int StartedAt;
            public int TimeoutMilliseconds;
            public Action<bool> Completed;
        }

        private const int MaximumPendingRequests = 12;
        private static readonly List<PendingRequest> Pending = new List<PendingRequest>();
        private static int _nextRequestId;

        public static int PendingCount { get { return Pending.Count; } }

        public static int Enqueue(Model model, int timeoutMilliseconds, Action<bool> completed)
        {
            if (timeoutMilliseconds < 1) timeoutMilliseconds = 5000;
            if (Pending.Count >= MaximumPendingRequests)
            {
                // No REQUEST_MODEL was issued for this rejected request.
                InvokeCompletion(completed, false);
                DiagnosticsManager.LogWarning("ModelStreaming", "Pending model request limit reached; request rejected.");
                return 0;
            }
            try
            {
                model.Request();
                _nextRequestId++;
                if (_nextRequestId <= 0) _nextRequestId = 1;
                Pending.Add(new PendingRequest
                {
                    Id = _nextRequestId,
                    Model = model,
                    StartedAt = GTA.Game.GameTime,
                    TimeoutMilliseconds = timeoutMilliseconds,
                    Completed = completed
                });
                return _nextRequestId;
            }
            catch (Exception ex)
            {
                DiagnosticsManager.LogException("ModelStreaming.Enqueue", ex);
                ReleaseModelIfUnused(model);
                InvokeCompletion(completed, false);
                return 0;
            }
        }

        public static void Update(int gameTime)
        {
            // Callbacks may enqueue or cancel other requests. Iterate over a snapshot
            // and resolve each request by ID so callback-side list mutations cannot
            // invalidate the enumeration index.
            PendingRequest[] snapshot = Pending.ToArray();
            for (int snapshotIndex = 0; snapshotIndex < snapshot.Length; snapshotIndex++)
            {
                PendingRequest request = snapshot[snapshotIndex];
                int pendingIndex = FindPendingIndex(request.Id);
                if (pendingIndex < 0) continue;

                bool loaded = false;
                bool failed = false;
                try
                {
                    loaded = request.Model.IsLoaded;
                    if (!loaded)
                    {
                        if (gameTime < request.StartedAt)
                            request.StartedAt = gameTime;
                        else if (gameTime - request.StartedAt >= request.TimeoutMilliseconds)
                            failed = true;
                    }
                }
                catch (Exception ex)
                {
                    failed = true;
                    DiagnosticsManager.LogException("ModelStreaming.Poll", ex);
                }

                if (!loaded && !failed) continue;

                pendingIndex = FindPendingIndex(request.Id);
                if (pendingIndex < 0) continue;
                Pending.RemoveAt(pendingIndex);
                try
                {
                    InvokeCompletion(request.Completed, loaded);
                }
                finally
                {
                    ReleaseModelIfUnused(request.Model);
                }
            }
        }

        private static int FindPendingIndex(int requestId)
        {
            for (int i = 0; i < Pending.Count; i++)
                if (Pending[i].Id == requestId) return i;
            return -1;
        }

        public static void Cancel(int requestId)
        {
            if (requestId == 0) return;
            for (int i = Pending.Count - 1; i >= 0; i--)
            {
                if (Pending[i].Id != requestId) continue;
                Model model = Pending[i].Model;
                Pending.RemoveAt(i);
                ReleaseModelIfUnused(model);
                return;
            }
        }

        public static void CancelAll()
        {
            HashSet<int> releasedHashes = new HashSet<int>();
            List<Model> modelsToRelease = new List<Model>();
            for (int i = 0; i < Pending.Count; i++)
            {
                Model model = Pending[i].Model;
                if (releasedHashes.Add(model.Hash))
                    modelsToRelease.Add(model);
            }
            Pending.Clear();

            for (int i = 0; i < modelsToRelease.Count; i++)
                ReleaseModel(modelsToRelease[i]);
        }

        private static void ReleaseModelIfUnused(Model model)
        {
            if (model == null) return;
            int hash = model.Hash;
            for (int i = 0; i < Pending.Count; i++)
                if (Pending[i].Model.Hash == hash)
                    return;
            ReleaseModel(model);
        }

        private static void InvokeCompletion(Action<bool> completed, bool loaded)
        {
            if (completed == null) return;
            try { completed(loaded); }
            catch (Exception ex) { DiagnosticsManager.LogException("ModelStreaming.Callback", ex); }
        }

        private static void ReleaseModel(Model model)
        {
            try { model.MarkAsNoLongerNeeded(); }
            catch (Exception ex) { DiagnosticsManager.LogException("ModelStreaming.Release", ex); }
        }
    }
}
