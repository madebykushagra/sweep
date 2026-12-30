// Made by Kushagra
// Rules, file scanning, safety checks and the move to the Recycle Bin.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Xml.Serialization;
using Microsoft.Win32.SafeHandles;

namespace Sweep
{
    public class Rule
    {
        public string Id = Guid.NewGuid().ToString("N");
        public string Folder = "";
        public bool Enabled;
        public int Age = 7;
        public int Unit = 1;          // 0 hours, 1 days, 2 weeks
        public int Every = 1;         // 0 hourly, 1 daily, 2 weekly, 3 at login
        public int Hour = 10;
        public int Day = 0;           // 0 Sunday
        public int TypeMode = 0;      // 0 all, 1 only these, 2 all but these
        public string Types = "";
        public string KeepNames = "";
        public bool Subfolders;
        public int AgeFrom = 0;       // 0 the file's own date, 1 the day it arrived in the folder
        public int Ask = 0;           // 0 first week, 1 always, 2 never
        public bool Notify;
        public DateTime Created = DateTime.Now;
        public DateTime LastRun = DateTime.MinValue;
        public bool Approved;
        public List<string> KeptFiles = new List<string>();

        public TimeSpan MaxAge
        {
            get { return TimeSpan.FromHours(Math.Max(1, Age) * (Unit == 0 ? 1 : Unit == 1 ? 24 : 168)); }
        }

        // Silent only after a week AND at least one cleanup you have seen and accepted.
        public bool MustAsk(DateTime now)
        {
            if (Ask == 1) return true;
            if (Ask == 2) return false;
            return !Approved || now - Created < TimeSpan.FromDays(7);
        }

        public bool Due(DateTime now, bool login)
        {
            if (!Enabled) return false;
            if (Every == 3) return login;
            if (LastRun > now) return true;   // clock was moved back
            if (Every == 0) return now - LastRun >= TimeSpan.FromMinutes(55);
            DateTime slot = now.Date.AddHours(Hour);
            if (Every == 2) slot = slot.AddDays(-(((int)now.DayOfWeek - Day + 7) % 7));
            if (slot > now) slot = slot.AddDays(Every == 2 ? -7 : -1);
            return LastRun < slot;
        }
    }

    public class Config
    {
        public List<Rule> Rules = new List<Rule>();
        public int Accent;
        public int X = -1, Y = -1, W = 820, H = 620;

        public static string Dir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sweep"); }
        }
        static string FilePath { get { return Path.Combine(Dir, "rules.xml"); } }

        // A damaged file gives no rules, so nothing is ever cleaned by mistake.
        public static Config Load()
        {
            try
            {
                using (FileStream f = File.OpenRead(FilePath))
                    return (Config)new XmlSerializer(typeof(Config)).Deserialize(f);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (InvalidOperationException) { }
            return new Config();
        }

        public void Save()
        {
            Directory.CreateDirectory(Dir);
            string tmp = FilePath + ".tmp";
            using (FileStream f = File.Create(tmp)) new XmlSerializer(typeof(Config)).Serialize(f, this);
            if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
            else File.Move(tmp, FilePath);
        }

        public static string HistoryPath { get { return Path.Combine(Dir, "history.txt"); } }

        public static void Log(string line)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.AppendAllText(HistoryPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "  " + line + Environment.NewLine);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    public static class Safety
    {
        static string Full(string p) { return Path.GetFullPath(p).TrimEnd('\\', '/') + Path.DirectorySeparatorChar; }
        static bool Inside(string child, string parent) { return child.StartsWith(parent, StringComparison.OrdinalIgnoreCase); }
        static string Get(Environment.SpecialFolder f) { return Environment.GetFolderPath(f); }

        // Returns null when the folder may be cleaned, otherwise the reason it may not.
        public static string Check(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return "That folder does not exist.";
            string f = Full(folder);
            if (f.StartsWith("\\\\")) return "Network folders have no Recycle Bin.";
            if (f == Full(Path.GetPathRoot(f))) return "A whole drive cannot be cleaned.";
            if (new DriveInfo(Path.GetPathRoot(f)).DriveType != DriveType.Fixed && Path.DirectorySeparatorChar == '\\')
                return "USB and network drives are not supported.";

            string[] system = {
                Get(Environment.SpecialFolder.Windows), Get(Environment.SpecialFolder.ProgramFiles),
                Environment.GetEnvironmentVariable("ProgramFiles(x86)"), Environment.GetEnvironmentVariable("ProgramW6432"),
                Get(Environment.SpecialFolder.CommonApplicationData), Get(Environment.SpecialFolder.ApplicationData),
                Get(Environment.SpecialFolder.LocalApplicationData) };
            foreach (string s in system)
                if (!string.IsNullOrEmpty(s) && (Inside(f, Full(s)) || Inside(Full(s), f)))
                    return "That is (or contains) a Windows or app data folder.";

            string home = Get(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(home) && Inside(Full(home), f)) return "Pick a folder inside your user folder, not all of it.";
            if (Inside(Full(AppDomain.CurrentDomain.BaseDirectory), f)) return "Sweep itself is inside that folder.";

            for (DirectoryInfo d = new DirectoryInfo(folder); d != null && d.Parent != null; d = d.Parent)
                if ((d.Attributes & FileAttributes.ReparsePoint) != 0 && Path.DirectorySeparatorChar == '\\' && !IsCloud(d))
                    return "That folder is a link to another place. Pick the real folder.";
            return null;
        }

        // OneDrive folders are reparse points too, but they are real folders.
        static bool IsCloud(DirectoryInfo d) { return d.FullName.IndexOf("OneDrive", StringComparison.OrdinalIgnoreCase) >= 0; }
    }

    public static class Scanner
    {
        [StructLayout(LayoutKind.Sequential)]
        struct BasicInfo { public long Created, Accessed, Written, Changed; public uint Attributes; }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetFileInformationByHandleEx(SafeFileHandle h, int kind, out BasicInfo info, int size);

        // Asks only for the file's dates, without opening its contents (so antivirus is not woken).
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

        // Progress and cancel, read by the "please wait" window.
        public static volatile int Seen;
        public static volatile bool Stop;
        public static DateTime Oldest;   // oldest matching file seen, to explain an empty result

        // The newest of: created, edited, and last moved or renamed. Returns false if unsure.
        static bool Stamp(FileInfo f, out DateTime when)
        {
            when = f.LastWriteTime > f.CreationTime ? f.LastWriteTime : f.CreationTime;
            // 0x80 read attributes, 7 share everything, 3 open existing
            using (SafeFileHandle h = CreateFileW(f.FullName, 0x80, 7, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                BasicInfo i;
                if (h.IsInvalid || !GetFileInformationByHandleEx(h, 0, out i, Marshal.SizeOf(typeof(BasicInfo)))) return false;
                if (i.Changed > 0 && DateTime.FromFileTime(i.Changed) > when) when = DateTime.FromFileTime(i.Changed);
                return true;
            }
        }

        static bool Like(string name, string pattern)
        {
            string rx = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
            return Regex.IsMatch(name, rx, RegexOptions.IgnoreCase);
        }

        static List<string> Split(string s)
        {
            List<string> list = new List<string>();
            foreach (string p in (s ?? "").Split(',', ';'))
                if (p.Trim().Length > 0) list.Add(p.Trim());
            return list;
        }

        public static bool Matches(Rule r, string name, string path)
        {
            if (r.KeptFiles.Exists(delegate(string k) { return string.Equals(k, path, StringComparison.OrdinalIgnoreCase); })) return false;
            foreach (string k in Split(r.KeepNames)) if (Like(name, k)) return false;
            if (r.TypeMode == 0) return true;
            bool listed = false;
            string ext = Path.GetExtension(name).TrimStart('.');
            foreach (string t in Split(r.Types))
                if (string.Equals(ext, t.TrimStart('*', '.'), StringComparison.OrdinalIgnoreCase)) listed = true;
            return r.TypeMode == 1 ? listed : !listed;
        }

        public static List<FileInfo> Old(Rule r, DateTime now)
        {
            List<FileInfo> found = new List<FileInfo>();
            Seen = 0; Stop = false; Oldest = DateTime.MaxValue;
            if (Safety.Check(r.Folder) == null) Walk(r, new DirectoryInfo(r.Folder), now - r.MaxAge, found);
            return found;
        }

        static void Walk(Rule r, DirectoryInfo dir, DateTime cutoff, List<FileInfo> found)
        {
            try
            {
                foreach (FileInfo f in dir.GetFiles())
                {
                    DateTime when;
                    if (Stop) return;
                    Seen++;
                    if ((f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                    if (!Matches(r, f.Name, f.FullName)) continue;
                    // A file's own date stays the same when it is moved or restored from the Recycle Bin.
                    if (r.AgeFrom == 0) when = f.LastWriteTime;
                    else if (!Stamp(f, out when)) continue;
                    if (when < Oldest) Oldest = when;
                    if (when < cutoff) found.Add(f);
                }
                if (!r.Subfolders) return;
                foreach (DirectoryInfo d in dir.GetDirectories())
                    if ((d.Attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) == 0)
                        Walk(r, d, cutoff, found);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    // Uses the Windows shell, and cancels any delete that would be permanent.
    public static class Bin
    {
        public static Func<string, bool> Recycle = ShellRecycle;
        public static volatile int Done;
        public static volatile bool Stop;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHCreateItemFromParsingName(string path, IntPtr ctx, ref Guid iid, out IntPtr item);

        [ComImport, Guid("3ad05575-8857-4850-9277-11b85bdb8e09")] class FileOperation { }

        [ComImport, Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileOperation
        {
            uint Advise(IProgressSink sink);
            void Unadvise(uint cookie);
            void SetOperationFlags(uint flags);
            void SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string m);
            void SetProgressDialog(IntPtr d);
            void SetProperties(IntPtr p);
            void SetOwnerWindow(IntPtr h);
            void ApplyPropertiesToItem(IntPtr item);
            void ApplyPropertiesToItems(IntPtr items);
            void RenameItem(IntPtr item, [MarshalAs(UnmanagedType.LPWStr)] string name, IntPtr sink);
            void RenameItems(IntPtr items, [MarshalAs(UnmanagedType.LPWStr)] string name);
            void MoveItem(IntPtr item, IntPtr dest, [MarshalAs(UnmanagedType.LPWStr)] string name, IntPtr sink);
            void MoveItems(IntPtr items, IntPtr dest);
            void CopyItem(IntPtr item, IntPtr dest, [MarshalAs(UnmanagedType.LPWStr)] string name, IntPtr sink);
            void CopyItems(IntPtr items, IntPtr dest);
            void DeleteItem(IntPtr item, IntPtr sink);
            void DeleteItems(IntPtr items);
            void NewItem(IntPtr dest, uint attr, [MarshalAs(UnmanagedType.LPWStr)] string name, [MarshalAs(UnmanagedType.LPWStr)] string template, IntPtr sink);
            [PreserveSig] int PerformOperations();
        }

        [ComVisible(true), Guid("04b0f1a7-9490-44bc-96e1-4296a31252e2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IProgressSink
        {
            [PreserveSig] int StartOperations();
            [PreserveSig] int FinishOperations(int hr);
            [PreserveSig] int PreRenameItem(uint f, IntPtr item, IntPtr name);
            [PreserveSig] int PostRenameItem(uint f, IntPtr item, IntPtr name, int hr, IntPtr made);
            [PreserveSig] int PreMoveItem(uint f, IntPtr item, IntPtr dest, IntPtr name);
            [PreserveSig] int PostMoveItem(uint f, IntPtr item, IntPtr dest, IntPtr name, int hr, IntPtr made);
            [PreserveSig] int PreCopyItem(uint f, IntPtr item, IntPtr dest, IntPtr name);
            [PreserveSig] int PostCopyItem(uint f, IntPtr item, IntPtr dest, IntPtr name, int hr, IntPtr made);
            [PreserveSig] int PreDeleteItem(uint f, IntPtr item);
            [PreserveSig] int PostDeleteItem(uint f, IntPtr item, int hr, IntPtr made);
            [PreserveSig] int PreNewItem(uint f, IntPtr dest, IntPtr name);
            [PreserveSig] int PostNewItem(uint f, IntPtr dest, IntPtr name, IntPtr template, uint attr, int hr, IntPtr made);
            [PreserveSig] int UpdateProgress(uint total, uint done);
            [PreserveSig] int ResetTimer();
            [PreserveSig] int PauseTimer();
            [PreserveSig] int ResumeTimer();
        }

        [ComVisible(true)]
        public class Guard : IProgressSink
        {
            public bool Recycled;
            public int StartOperations() { return 0; }
            public int FinishOperations(int hr) { return 0; }
            public int PreRenameItem(uint f, IntPtr a, IntPtr b) { return 0; }
            public int PostRenameItem(uint f, IntPtr a, IntPtr b, int hr, IntPtr c) { return 0; }
            public int PreMoveItem(uint f, IntPtr a, IntPtr b, IntPtr c) { return 0; }
            public int PostMoveItem(uint f, IntPtr a, IntPtr b, IntPtr c, int hr, IntPtr d) { return 0; }
            public int PreCopyItem(uint f, IntPtr a, IntPtr b, IntPtr c) { return 0; }
            public int PostCopyItem(uint f, IntPtr a, IntPtr b, IntPtr c, int hr, IntPtr d) { return 0; }
            // 0x80 = this item will go to the Recycle Bin. Without it, abort.
            public int PreDeleteItem(uint f, IntPtr item) { return (f & 0x80) != 0 ? 0 : unchecked((int)0x80004004); }
            public int PostDeleteItem(uint f, IntPtr item, int hr, IntPtr made) { if (hr >= 0 && made != IntPtr.Zero) Recycled = true; return 0; }
            public int PreNewItem(uint f, IntPtr a, IntPtr b) { return 0; }
            public int PostNewItem(uint f, IntPtr a, IntPtr b, IntPtr c, uint d, int hr, IntPtr e) { return 0; }
            public int UpdateProgress(uint total, uint done) { return 0; }
            public int ResetTimer() { return 0; }
            public int PauseTimer() { return 0; }
            public int ResumeTimer() { return 0; }
        }

        static bool ShellRecycle(string path)
        {
            IntPtr item = IntPtr.Zero;
            object o = null;
            try
            {
                Guid iid = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe");
                if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out item) != 0) return false;
                o = new FileOperation();
                IFileOperation op = (IFileOperation)o;
                Guard guard = new Guard();
                op.Advise(guard);
                // silent, no questions, no error boxes, recycle
                op.SetOperationFlags(0x4 | 0x10 | 0x40 | 0x400 | 0x2000 | 0x00080000);
                op.DeleteItem(item, IntPtr.Zero);
                op.PerformOperations();
                return guard.Recycled;
            }
            catch (COMException) { return false; }
            catch (InvalidCastException) { return false; }
            finally
            {
                if (item != IntPtr.Zero) Marshal.Release(item);
                if (o != null) Marshal.ReleaseComObject(o);
            }
        }

        // Moves the files, writes history, and returns how many went.
        public static int Move(Rule r, IEnumerable<FileInfo> files)
        {
            int moved = 0;
            Done = 0; Stop = false;
            foreach (FileInfo f in files)
            {
                if (Stop) break;
                Done++;
                if (Recycle(f.FullName)) { moved++; Config.Log("Moved to Recycle Bin: " + f.FullName); }
                else Config.Log("Kept (could not go to the Recycle Bin): " + f.FullName);
            }
            return moved;
        }
    }
}
