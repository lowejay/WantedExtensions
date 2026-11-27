using System;
using System.Collections.Generic;

namespace WantedExtensions.Core
{
    public static class Maintenance
    {
        // Only a settings failure should invalidate settings. Isolate each board so one
        // incompatible chest cannot stop other chests or pending payment reconciliation.
        public static void Run(Action refreshSettings, IEnumerable<Action> resizeBoards, Action retryPayments,
            Action<Exception> settingsError, Action<Exception> resizeError, Action<Exception> paymentError)
        {
            try { refreshSettings(); }
            catch (Exception e) { settingsError(e); }
            foreach (var resize in resizeBoards)
            {
                try { resize(); }
                catch (Exception e) { resizeError(e); }
            }
            try { retryPayments(); }
            catch (Exception e) { paymentError(e); }
        }
    }
}
