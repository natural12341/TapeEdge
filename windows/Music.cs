using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Storage.Streams;
using Windows.Media.Control;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace Tape {
    public enum Transport { Toggle, Previous, Next, Seek }

    public sealed class Track {
        public bool Connected { get; internal set; }
        public string Title { get; internal set; }
        public string Artist { get; internal set; }
        public string Album { get; internal set; }
        public string Error { get; internal set; }
        public byte[] Cover { get; internal set; }
        public bool Playing { get; internal set; }
        public bool CanToggle { get; internal set; }
        public bool CanPrevious { get; internal set; }
        public bool CanNext { get; internal set; }
        public bool CanSeek { get; internal set; }
        public TimeSpan Duration { get; internal set; }
        internal TimeSpan Offset;
        internal DateTimeOffset Stamp;
        internal double Rate;
        internal Track() { Title = Artist = Album = Error = ""; }

        public TimeSpan Position { get { return At(DateTimeOffset.UtcNow); } }
        internal TimeSpan At(DateTimeOffset now) {
            double elapsed = Playing && Stamp != default(DateTimeOffset) ?
                Math.Max(0, (now - Stamp).TotalSeconds) * Rate : 0;
            double seconds = Math.Max(0, Offset.TotalSeconds + elapsed);
            return Duration <= TimeSpan.Zero ? TimeSpan.Zero :
                TimeSpan.FromTicks((long)Math.Min(Duration.Ticks, seconds * TimeSpan.TicksPerSecond));
        }
    }

    // Public entry points are serialized. All WinRT calls take place on a worker thread.
    public sealed class Music : IDisposable {
        public const string AppId = "ru.yandex.desktop.music";
        readonly SemaphoreSlim gate = new SemaphoreSlim(1,1);
        Manager manager;
        Session session;
        volatile bool disposed;
        int dirty = 1;
        DateTime nextRefresh;
        Track metadata = new Track();
        volatile Track current = new Track();
        public Track Current { get { return current; } }
        public string LastError { get; private set; }

        public static bool IsTarget(string id) {
            return string.Equals(id, AppId, StringComparison.OrdinalIgnoreCase);
        }
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr handle);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr handle);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr handle,int flag);
        public static void OpenPlayer() {
            foreach(var app in Process.GetProcessesByName("Яндекс Музыка")){
                using(app){
                    try{
                        var window=app.MainWindowHandle;
                        if(window==IntPtr.Zero)continue;
                        if(IsIconic(window))ShowWindowAsync(window,9);
                        if(SetForegroundWindow(window))return;
                    }catch(InvalidOperationException){}
                }
            }
            string shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Яндекс Музыка.lnk");
            string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                      "Programs", "YandexMusic", "Яндекс Музыка.exe");
            if (File.Exists(exe)) Process.Start(exe);
            else if (File.Exists(shortcut)) Process.Start(shortcut);
            else throw new FileNotFoundException("Откройте приложение Яндекс Музыка через меню «Пуск».");
        }

        // Framework compiler uses the individual system winmd files. Adapt IAsyncOperation
        // directly, without a Windows SDK or third-party WinRT runtime.
        static async Task<T> Read<T>(IAsyncOperation<T> operation) {
            var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            operation.Completed = (op, state) => {
                try { done.TrySetResult(op.GetResults()); }
                catch (Exception ex) { done.TrySetException(ex); }
            };
            using (var limit = new CancellationTokenSource(3500))
            using (limit.Token.Register(() => {
                if (done.TrySetException(new TimeoutException("Windows не ответила вовремя."))) {
                    try { operation.Cancel(); } catch { }
                }
            })) return await done.Task.ConfigureAwait(false);
        }

        static async Task<byte[]> Cover(IRandomAccessStreamReference reference) {
            if (reference == null) return null;
            using (var stream = await Read(reference.OpenReadAsync())) {
                if (stream.Size == 0 || stream.Size > 8 * 1024 * 1024) return null;
                uint size = (uint)stream.Size;
                using (var reader = new DataReader(stream.GetInputStreamAt(0))) {
                    var load = reader.LoadAsync(size);
                    uint count = await Read<uint>(load);
                    if (count != size) return null;
                    var bytes = new byte[count];
                    reader.ReadBytes(bytes);
                    return bytes;
                }
            }
        }

        void Changed(Session s, MediaPropertiesChangedEventArgs e) { Interlocked.Exchange(ref dirty, 1); }
        void Bind(Session value) {
            if (object.ReferenceEquals(session, value)) return;
            if (session != null) {
                try { session.MediaPropertiesChanged -= Changed; } catch { }
            }
            session = value;
            metadata = new Track();
            Interlocked.Exchange(ref dirty, 1);
            if (session != null) {
                try { session.MediaPropertiesChanged += Changed; } catch { }
            }
        }
        async Task<Session> Find() {
            if (manager == null) manager = await Read(Manager.RequestAsync());
            if (disposed) return null;
            var matches = manager.GetSessions().Where(s => IsTarget(s.SourceAppUserModelId)).ToArray();
            Bind(matches.FirstOrDefault(s => s.GetPlaybackInfo().PlaybackStatus == Status.Playing)
                 ?? matches.FirstOrDefault());
            return session;
        }
        static string Message(Exception ex) {
            if (ex is UnauthorizedAccessException) return "Windows ограничила доступ к медиасессиям.";
            return ex.Message;
        }
        async Task<Track> Refresh() {
            var s = await Find();
            if (s == null) return new Track();
            if (Interlocked.Exchange(ref dirty,0) != 0 || DateTime.UtcNow >= nextRefresh) {
                var info = await Read(s.TryGetMediaPropertiesAsync());
                var next = new Track { Title = info.Title ?? "", Artist = info.Artist ?? "",
                                       Album = info.AlbumTitle ?? "" };
                if (next.Artist.Length == 0) next.Artist = info.AlbumArtist ?? "";
                bool retry = false;
                try { next.Cover = await Cover(info.Thumbnail); }
                catch { retry = true; }
                metadata = next;
                nextRefresh = DateTime.UtcNow.AddSeconds(retry || next.Cover == null ? 5 : 45);
            }
            var p = s.GetPlaybackInfo();
            var c = p.Controls;
            var t = s.GetTimelineProperties();
            bool playing = p.PlaybackStatus == Status.Playing;
            return new Track {
                Connected = true, Title = metadata.Title, Artist = metadata.Artist,
                Album = metadata.Album, Cover = metadata.Cover, Playing = playing,
                CanToggle = c.IsPlayPauseToggleEnabled || (playing ? c.IsPauseEnabled : c.IsPlayEnabled),
                CanPrevious = c.IsPreviousEnabled, CanNext = c.IsNextEnabled,
                CanSeek = c.IsPlaybackPositionEnabled && t.EndTime > t.StartTime,
                Duration = t.EndTime > t.StartTime ? t.EndTime - t.StartTime : TimeSpan.Zero,
                Offset = t.Position - t.StartTime, Stamp = t.LastUpdatedTime, Rate = p.PlaybackRate ?? 1
            };
        }
        public Task<Track> PollAsync() {
            return Task.Run(async () => {
                await gate.WaitAsync();
                try {
                    if (disposed) return current;
                    current = await Refresh();
                } catch (Exception ex) {
                    Bind(null);
                    manager = null;
                    current = new Track { Error = Message(ex) };
                } finally { gate.Release(); }
                return current;
            });
        }
        public Task<bool> SendAsync(Transport action, double fraction = 0) {
            return Task.Run(async () => {
                await gate.WaitAsync();
                try {
                    LastError = "";
                    if (disposed) return false;
                    var s = await Find();
                    if (s == null) { LastError = "Нет активного плеера Яндекс Музыки."; return false; }
                    var info = s.GetPlaybackInfo();
                    var c = info.Controls;
                    bool result = false;
                    switch (action) {
                        case Transport.Toggle:
                            if (c.IsPlayPauseToggleEnabled) result = await Read(s.TryTogglePlayPauseAsync());
                            else if (info.PlaybackStatus == Status.Playing && c.IsPauseEnabled)
                                result = await Read(s.TryPauseAsync());
                            else if (info.PlaybackStatus != Status.Playing && c.IsPlayEnabled)
                                result = await Read(s.TryPlayAsync());
                            break;
                        case Transport.Previous:
                            if (c.IsPreviousEnabled) result = await Read(s.TrySkipPreviousAsync());
                            break;
                        case Transport.Next:
                            if (c.IsNextEnabled) result = await Read(s.TrySkipNextAsync());
                            break;
                        case Transport.Seek:
                            if (!c.IsPlaybackPositionEnabled || !(fraction >= 0 && fraction <= 1)) break;
                            var t = s.GetTimelineProperties();
                            if (t.EndTime <= t.StartTime) break;
                            long position = t.StartTime.Ticks + (long)((t.EndTime-t.StartTime).Ticks*fraction);
                            if (t.MaxSeekTime > t.MinSeekTime)
                                position = Math.Max(t.MinSeekTime.Ticks, Math.Min(position,t.MaxSeekTime.Ticks));
                            result = await Read(s.TryChangePlaybackPositionAsync(position));
                            break;
                    }
                    if (!result) LastError = "Плеер не принял команду.";
                    else if (action == Transport.Previous || action == Transport.Next)
                        Interlocked.Exchange(ref dirty,1);
                    return result;
                } catch (Exception ex) {
                    LastError = Message(ex);
                    Bind(null);
                    manager = null;
                    return false;
                } finally { gate.Release(); }
            });
        }
        public void Dispose() {
            disposed = true;
            if (gate.Wait(0)) {
                try { Bind(null); manager = null; } finally { gate.Release(); }
            } else Task.Run(async () => {
                await gate.WaitAsync();
                try { Bind(null); manager = null; } finally { gate.Release(); }
            });
        }
    }
}
