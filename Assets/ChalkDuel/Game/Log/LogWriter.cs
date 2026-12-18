using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace ChalkDuel.Game.Log
{
    /// <summary>
    /// プレイログのファイルへの追記。メインスレッドはバイト列をわたすだけで、書くのは書き出し用のスレッド（1本）。
    /// DrainNow（アプリが裏に回るときなど）はメインスレッドでその場で書き切る。
    /// 順番が入れかわらないように、取り出しと書きこみはいつも fileLock の中で行う。
    /// </summary>
    public sealed class LogWriter : IDisposable
    {
        private readonly object qLock = new object();
        private readonly object fileLock = new object();
        private readonly Queue<byte[]> queue = new Queue<byte[]>();
        private readonly AutoResetEvent wake = new AutoResetEvent(false);
        private readonly Thread thread;
        private FileStream fs;
        private volatile bool stop;
        private long written;

        public string Path { get; private set; }
        /// <summary>ファイルに書いたバイト数</summary>
        public long BytesWritten { get { return Interlocked.Read(ref written); } }
        /// <summary>書けなかったときのエラー（なければ null）</summary>
        public string Error { get; private set; }

        public LogWriter(string path)
        {
            Path = path;
            fs = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read);
#if UNITY_WEBGL && !UNITY_EDITOR
            // ブラウザ版はスレッドが無いので、書き出し用のスレッドは作らずに Enqueue のたびその場で書く
            thread = null;
#else
            thread = new Thread(Run);
            thread.IsBackground = true;
            thread.Name = "ChalkDuel.LogWriter";
            thread.Start();
#endif
        }

        /// <summary>書く分をわたす（メインスレッドから）。書くのは書き出し用のスレッド</summary>
        public void Enqueue(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0 || stop) return;
            lock (qLock) queue.Enqueue(bytes);
            if (thread == null) { Drain(); return; }
            wake.Set();
        }

        /// <summary>たまっている分を、呼んだスレッドでその場で書き切る</summary>
        public void DrainNow()
        {
            Drain();
        }

        private void Run()
        {
            while (!stop)
            {
                wake.WaitOne(1000);
                Drain();
            }
        }

        private void Drain()
        {
            lock (fileLock)
            {
                if (fs == null) return;
                bool any = false;
                while (true)
                {
                    byte[] b;
                    lock (qLock)
                    {
                        if (queue.Count == 0) break;
                        b = queue.Dequeue();
                    }
                    try
                    {
                        fs.Write(b, 0, b.Length);
                        Interlocked.Add(ref written, b.Length);
                        any = true;
                    }
                    catch (Exception e)
                    {
                        Error = e.Message;
                    }
                }
                if (any)
                {
                    try { fs.Flush(); }
                    catch (Exception e) { Error = e.Message; }
                }
            }
        }

        /// <summary>残りを書き切って閉じる（何回呼んでもよい）</summary>
        public void Dispose()
        {
            if (stop && fs == null) return;
            stop = true;
            wake.Set();
            if (thread != null && thread.IsAlive && Thread.CurrentThread != thread) thread.Join(2000);
            Drain();
            lock (fileLock)
            {
                if (fs != null)
                {
                    try { fs.Dispose(); }
                    catch (Exception e) { Error = e.Message; }
                    fs = null;
                }
            }
        }
    }
}
