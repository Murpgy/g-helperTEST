using System.Diagnostics;
using System.Threading.Channels;
using GHelper.Helpers;

public static class Logger
{
    public static string appPath = Environment.GetFolderPath(ProcessHelper.IsRunningAsSystem() ? Environment.SpecialFolder.CommonApplicationData : Environment.SpecialFolder.ApplicationData) + "\\GHelper";
    public static string logFile = appPath + "\\log.txt";

    // Rotate when the log grows beyond this size. Only one previous file is kept.
    private const long MaxLogBytes = 512 * 1024;

    // Bounded so a stalled disk can never grow the queue without limit: when
    // the writer falls behind, the oldest lines are dropped instead of
    // blocking (or consuming the whole process's memory).
    private static readonly Channel<string> _queue = Channel.CreateBounded<string>(
        new BoundedChannelOptions(8192)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });

    private static readonly ManualResetEventSlim _writerDone = new(false);
    private static StreamWriter? _writer;

    static Logger()
    {
        // Flush whatever is still buffered on exit, but never hang the exit
        // on an unresponsive disk.
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            _queue.Writer.TryComplete();
            _writerDone.Wait(500);
        };

        var thread = new Thread(WriterLoop)
        {
            IsBackground = true,
            Name = "GHelper.Log",
            Priority = ThreadPriority.BelowNormal
        };
        thread.Start();
    }

    public static void WriteLine(string logMessage)
    {
        string line = $"{DateTime.Now}: {logMessage}";
        Debug.WriteLine(line);

        // Never block. With DropOldest a full queue silently discards the
        // oldest entries, so a stalled disk costs log history, not the UI.
        _queue.Writer.TryWrite(line);
    }

    private static void WriterLoop()
    {
        int pending = 0;

        foreach (string line in _queue.Reader.ReadAllAsync().ToBlockingEnumerable())
        {
            try
            {
                if (_writer is null || _writer.BaseStream.Position > MaxLogBytes)
                    OpenWriter();

                _writer!.WriteLine(line);
                pending++;

                // Batch under load, flush quickly when caught up so recent
                // lines survive a crash. No fsync is ever requested: the OS
                // cache is the durability boundary we actually need here.
                if (pending >= 32 || _queue.Reader.Count == 0)
                {
                    _writer.Flush();
                    pending = 0;
                }
            }
            catch
            {
                // Disk unavailable: drop the writer and retry on the next line.
                try { _writer?.Dispose(); } catch { }
                _writer = null;
            }
        }

        try { _writer?.Flush(); } catch { }
        try { _writer?.Dispose(); } catch { }
        _writerDone.Set();
    }

    private static void OpenWriter()
    {
        try { _writer?.Dispose(); } catch { }
        _writer = null;

        try
        {
            Directory.CreateDirectory(appPath);
            if (File.Exists(logFile) && new FileInfo(logFile).Length > MaxLogBytes)
                File.Move(logFile, logFile + ".1", overwrite: true);
        }
        catch { }

        _writer = new StreamWriter(new FileStream(logFile, FileMode.Append, FileAccess.Write,
            FileShare.ReadWrite | FileShare.Delete, 64 * 1024, FileOptions.SequentialScan))
        {
            AutoFlush = false
        };
    }

    public static void Cleanup()
    {
        // Kept for API compatibility: rotation now happens in the writer
        // thread by size, so there is no random full-file rewrite anymore.
    }
}
