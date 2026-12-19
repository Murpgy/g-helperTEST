namespace GHelper.Helpers
{
    public static class MemoryHelper
    {
        public static void TrimAfter(Task? prerequisite = null, TimeSpan? timeout = null)
        {
            Task.Run(async () =>
            {
                if (prerequisite != null)
                {
                    try
                    {
                        await prerequisite.WaitAsync(timeout ?? TimeSpan.FromSeconds(3));
                    }
                    catch { }
                }

                Trim();
            });
        }

        private static void Trim()
        {
            // Deliberately no SetProcessWorkingSetSize here. Trimming the
            // working set forces the next window activation to fault every
            // page back in from disk, which is exactly what made the UI
            // unresponsive on a slow or stalled volume. The OS already
            // manages the working set; a managed GC is all we do.
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized);
        }
    }
}
