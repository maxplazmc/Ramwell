using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

// A separate console entry point. Only known Ramwell requests are dispatched.
// Nothing typed into this prompt is ever passed to a shell or an online service.
static class RamwellCommand
{
    [STAThread]
    static int Main(string[] args)
    {
        try { return new Program.Terminal().Run(args); }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Ramwell could not finish. " + ex.Message);
            return 1;
        }
    }
}

partial class Program
{
    internal sealed class Terminal
    {
        const double GiB = 1073741824.0;
        readonly Stopwatch clock = Stopwatch.StartNew();
        long nextScan;
        bool protectionReady, leaving;
        static readonly Version version = new Version(typeof(Terminal).Assembly.GetName().Version.ToString(3));
        string lastApp;
        List<Row> current = new List<Row>();
        readonly bool interactive = !Console.IsInputRedirected && !Console.IsOutputRedirected;

        internal int Run(string[] args)
        {
            if (args.Length != 0)
                return Execute(string.Join(" ", args), interactive, true) ? 0 : 2;

            Accent("  [o_o]  RAMWELL  /  CMD  " + version + "     Local memory assistant\n");
            Status();
            Console.WriteLine("  Ask 'what uses the most RAM?' or 'what is chrome?'");
            Console.WriteLine("  close    end    apps    specs    top    watch    smart clean    update    help    exit");
            Console.WriteLine("  Type 'close' to pick an app or 'end' to pick one background process.");
            Console.WriteLine("  Learning in this session. Smart Clean needs at least 45 quiet seconds.");
            Sample();
            while (true)
            {
                if (interactive) Accent("\n  ramwell > ");
                string input = ReadWithSamples();
                if (input == null) return 0;
                string request = input.Trim();
                if (request.Length == 0) continue;
                try { Execute(request, interactive); }
                catch (Exception ex) { Console.Error.WriteLine("  Could not complete that request. " + Display(ex.Message)); }
                if (leaving) return 0;
            }
        }

        void Accent(string value)
        {
            if (!interactive) { Console.Write(value); return; }
            var previous = Console.ForegroundColor;
            try { Console.ForegroundColor = ConsoleColor.Cyan; Console.Write(value); }
            finally { Console.ForegroundColor = previous; }
        }

        // Scan only while this process is open, including while the user types.
        // Keep all model updates on the main thread.
        string ReadWithSamples()
        {
            if (!interactive) return Console.ReadLine();
            var line = Task.Run(() => Console.ReadLine());
            while (!line.Wait((int)Math.Max(1, nextScan - clock.ElapsedMilliseconds))) Sample();
            Sample();
            return line.Result;
        }

        static bool ReadProtection()
        {
            try
            {
                keep = new HashSet<string>(File.ReadAllLines(file), StringComparer.OrdinalIgnoreCase);
                return true;
            }
            catch (FileNotFoundException) { keep.Clear(); return true; }
            catch (DirectoryNotFoundException) { keep.Clear(); return true; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        void Sample()
        {
            if (clock.ElapsedMilliseconds < nextScan) return;
            protectionReady = ReadProtection();
            try { LoadTrust(); }
            catch (IOException) { trust.Clear(); }
            catch (UnauthorizedAccessException) { trust.Clear(); }
            try { current = Merge(current, Scan(), DateTime.UtcNow); }
            catch (Exception)
            {
                protectionReady = false;
                current.Clear();
                Console.Error.WriteLine("  Process data unavailable. Waiting for the next scan.");
            }
            nextScan = clock.ElapsedMilliseconds + 3000;
        }

        internal static List<Row> Merge(IEnumerable<Row> previous, IEnumerable<Row> fresh, DateTime now)
        {
            var old = previous.ToDictionary(r => r.Id);
            var result = new List<Row>();
            foreach (var next in fresh)
            {
                next.ObservedState = next.State;
                if (keep.Contains(next.Name)) next.State = "Protected";
                Row row;
                if (!old.TryGetValue(next.Id, out row) || !SameTask(row, next)) row = next;
                row.ObservedState = next.ObservedState;
                row.Learn(next, now);
                row.Update(next);
                result.Add(row);
            }
            return result;
        }

        static bool SameTask(Row a, Row b)
        {
            return a.Id == b.Id && a.Start > 0 && a.Start == b.Start && a.Name == b.Name &&
                string.Equals(a.ImagePath, b.ImagePath, StringComparison.OrdinalIgnoreCase);
        }

        static string Display(string input)
        {
            // Metadata can contain control characters, including terminal escape sequences.
            return Regex.Replace(input ?? "", @"[\p{Cc}\p{Cf}]", " ");
        }

        static string ShortName(string name)
        {
            string text = Display(name);
            return text.Length <= 24 ? text : text.Substring(0, 21) + "...";
        }

        static Memory ReadMemory()
        {
            var m = new Memory();
            m.size = (uint)Marshal.SizeOf(m);
            if (!GlobalMemoryStatusEx(ref m) || m.total == 0 || m.free > m.total)
                throw new InvalidOperationException("Windows memory totals are unavailable.");
            return m;
        }

        void Status()
        {
            Memory m = ReadMemory();
            int bars = Math.Max(0, Math.Min(20, (int)Math.Round(m.load / 5.0)));
            Accent("  [" + new string('#', bars) + new string('-', 20 - bars) + "] ");
            Console.WriteLine("{0}%   {1:F2} / {2:F2} GiB used   {3:F2} GiB available",
                m.load, (m.total - m.free) / GiB, m.total / GiB, m.free / GiB);
            Console.WriteLine(m.load >= 85
                ? "  Memory use is high. If your PC feels slow, try 'top' and review suggestions."
                : "  If your PC feels responsive, you can leave memory alone.");
        }

        void Top(int limit)
        {
            var groups = current.GroupBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => new { Name = g.Key, Size = g.Sum(r => r.MB), Count = g.Count() })
                .OrderByDescending(g => g.Size).Take(limit);
            Accent("  Name                          MiB    Processes\n");
            foreach (var app in groups)
                Console.WriteLine("  {0,-24} {1,9:N1} {2,9}", ShortName(app.Name), app.Size, app.Count);
            Console.WriteLine("  Shared memory can count more than once. Try 'find NAME' for PIDs.");
        }

        static void PrintRows(IEnumerable<Row> source, int limit = 20)
        {
            var matches = source.OrderByDescending(r => r.MB).ToArray();
            if (matches.Length == 0) { Console.WriteLine("  No matching tasks."); return; }
            Console.WriteLine("      PID  Process                         MiB  State");
            foreach (Row row in matches.Take(limit))
                Console.WriteLine("  {0,7}  {1,-24}  {2,9:N1}  {3}", row.Id, ShortName(row.Name), row.MB,
                    row.Eligible ? row.Score : row.State);
            if (matches.Length > limit) Console.WriteLine("  Showing {0} of {1}. Narrow your search.", limit, matches.Length);
        }

        IEnumerable<Row> Find(string query)
        {
            int pid;
            if (int.TryParse(query, out pid)) return current.Where(r => r.Id == pid);
            if (query.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                query = query.Substring(0, query.Length - 4);
            var exact = current.Where(r => string.Equals(r.Name, query, StringComparison.OrdinalIgnoreCase));
            return exact.Any() ? exact : current.Where(r => r.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        void Explain(string query)
        {
            if (Regex.IsMatch(query, @"^(it|that|that app)$", RegexOptions.IgnoreCase))
            {
                if (lastApp == null) { Console.WriteLine("  Which app? Try 'explain chrome'."); return; }
                query = lastApp;
            }
            var matches = Find(query).OrderByDescending(r => r.CanClose).ThenByDescending(r => r.MB).ToArray();
            if (matches.Length == 0)
            {
                string known = ProductGuide(query);
                Console.WriteLine("  No running match. " + (known ?? "Try 'find' with a shorter name."));
                return;
            }
            Row task = matches[0];
            if (matches.Any(r => !string.Equals(task.Name, r.Name, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(task.ImagePath, r.ImagePath, StringComparison.OrdinalIgnoreCase)))
            {
                PrintRows(matches);
                Console.WriteLine("  Multiple matches. Use 'explain PID' to choose one.");
                return;
            }
            lastApp = task.Name;
            if (matches.Length > 1)
                Console.WriteLine("  {0} matches, {1:N1} MiB combined. Showing {2}.", matches.Length, matches.Sum(r => r.MB), task.CanClose ? "the window owner" : "the largest process");
            Console.WriteLine("  {0}  /  PID {1}  /  {2:N1} MiB  /  {3}", Display(task.Name), task.Id, task.MB, task.State);
            Console.WriteLine("  Your label: " + task.Trust + (task.CanClose ? "  /  Review with close " + task.Id : ""));
            Console.WriteLine("  " + Display(DescribeLocal(task.Name, task.ImagePath)));
            bool optional;
            Console.WriteLine("  " + Display(CloseAdvice(task, out optional)));
            if (task.Eligible) Console.WriteLine("  " + Display(task.Why));
        }

        void Specs()
        {
            Status();
            Accent("\n  PC specifications\n");
            foreach (var entry in Hardware())
            {
                Accent("  " + entry.Key + "\n");
                foreach (var value in entry.Value.Split('\n'))
                    Console.WriteLine("    " + (string.IsNullOrWhiteSpace(value) ? "Unavailable" : Display(value).Replace(" · ", " / ")));
            }
        }

        internal static Row[] Targets(IEnumerable<Row> tasks, bool process)
        {
            return tasks.Where(r => process ? CanEnd(r) : r.CanClose && r.Id != self)
                .OrderByDescending(r => r.MB).ThenBy(r => r.Id).ToArray();
        }

        internal static bool CanEnd(Row row)
        {
            return row.Id > 0 && row.Id != self && row.Start > 0 && row.UserApp &&
                !row.HasWindow && !string.IsNullOrEmpty(row.ImagePath) &&
                (row.Eligible || row.State == "App open");
        }

        internal static bool ConfirmClose(string input, bool force, int id)
        {
            string answer = (input ?? "").Trim();
            string verb = force ? "end" : "close";
            return answer.Equals(verb + " " + id, StringComparison.OrdinalIgnoreCase) ||
                (force ? answer.Equals("end", StringComparison.OrdinalIgnoreCase) :
                    answer.Equals("y", StringComparison.OrdinalIgnoreCase) ||
                    answer.Equals("yes", StringComparison.OrdinalIgnoreCase));
        }

        // A menu number refers only to this frozen list. Outside the menu a
        // number is always a PID, even when it is smaller than the list size.
        internal static Row[] Matches(Row[] choices, string query, out bool exact)
        {
            exact = false;
            if (query.Length == 0) return choices;
            int pid;
            if (int.TryParse(query, out pid))
            {
                exact = true;
                return choices.Where(r => r.Id == pid).ToArray();
            }
            string name = Regex.Replace(query, @"\.exe$", "", RegexOptions.IgnoreCase);
            if (name.Length == 0) return new Row[0];
            var full = choices.Where(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (full.Length != 0) { exact = true; return full; }
            return choices.Where(r => r.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
        }

        Row PickTarget(bool process, string query, bool canPrompt)
        {
            var choices = Targets(current, process);
            bool exact;
            var list = Matches(choices, query, out exact);
            if (exact && list.Length == 1) return list[0];
            const int page = 12;
            int start = 0;
            while (true)
            {
                if (list.Length == 0)
                {
                    Console.WriteLine(process ? "  No eligible background process. Try 'close' for open apps." :
                        "  No matching app window. Try 'end' for background processes.");
                    if (query.Length > 0 && !process)
                    {
                        var helper = Find(query).Take(2).ToArray();
                        if (helper.Length == 1 && !string.IsNullOrEmpty(helper[0].ImagePath))
                            foreach (var app in choices.Where(r => string.Equals(r.ImagePath, helper[0].ImagePath, StringComparison.OrdinalIgnoreCase)))
                                Console.WriteLine("  Window owner: {0}   Try close {1}", ShortName(app.Name), app.Id);
                    }
                    return null;
                }
                Accent(process ? "  END ONE BACKGROUND PROCESS\n" : "  CLOSE AN APP AND REVIEW ITS HELPERS\n");
                Console.WriteLine("    #   {0,-24}       MiB      PID", process ? "Process" : "App");
                int stop = canPrompt ? Math.Min(start + page, list.Length) : list.Length;
                for (int i = start; i < stop; ++i)
                {
                    var row = list[i];
                    Console.WriteLine("  {0,3}   {1,-24} {2,9:N1}  {3,7}{4}", i + 1, ShortName(row.Name), row.MB, row.Id,
                        row.State == "App open" ? "  App helper" : row.IsProtected ? "  Protected" : "");
                }
                if (!canPrompt) return null;
                if (list.Length > page) Console.WriteLine("  {0}-{1} of {2}   N next / B back", start+1, stop, list.Length);
                Accent("  Pick a number or type a name to filter. Enter cancels > ");
                string answer = (Console.ReadLine() ?? "").Trim();
                if (answer == "" || answer.Equals("cancel", StringComparison.OrdinalIgnoreCase)) return null;
                if (list.Length > page && answer.Equals("n", StringComparison.OrdinalIgnoreCase)) { if (stop < list.Length) start = stop; continue; }
                if (list.Length > page && answer.Equals("b", StringComparison.OrdinalIgnoreCase)) { if (start > 0) start -= page; continue; }
                int number;
                if (int.TryParse(answer, out number))
                {
                    if (number > start && number <= stop) return list[number - 1];
                    Console.WriteLine("  Choose a number in the # column.");
                    continue;
                }
                var filtered = Matches(choices, answer, out exact);
                if (filtered.Length == 0) { Console.WriteLine("  No match. Try another name."); continue; }
                if (exact && filtered.Length == 1) return filtered[0];
                list = filtered;
                start = 0;
            }
        }

        // End just one explicitly selected task. Never fall through to ending
        // a name group or another PID if its identity or protection changes.
        bool EndProcess(Row target)
        {
            using (var member = CloseMember.Open(target.Id))
            {
                if (member == null || member.Started != target.Start || member.Name != target.Name ||
                    !string.Equals(member.PathName, target.ImagePath, StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("  That process changed or is unavailable. Nothing ended.");
                    return false;
                }
                Accent("  End only " + Display(member.Name) + "?\n");
                Console.WriteLine("  PID {0}  /  {1:N1} MiB   {2}", member.Id, member.MB, Display(member.PathName));
                Console.WriteLine("  This stops the process immediately. You could lose unsaved work or interrupt an app.");
                Accent("  Type END to stop it, or press Enter to cancel > ");
                if (!ConfirmClose(Console.ReadLine(), true, member.Id))
                {
                    Console.WriteLine("  Cancelled. Nothing ended.");
                    return false;
                }
                nextScan = 0;
                Sample();
                var now = current.FirstOrDefault(r => SameTask(r, target));
                if (!protectionReady || now == null || !CanEnd(now) || !member.Verify() ||
                    Check(member.App, member.App.Handle, Active()) != "Background")
                {
                    Console.WriteLine("  Process changed, protected or unavailable. No end request sent.");
                    return false;
                }
                member.App.Kill();
                bool exited = member.App.WaitForExit(1600);
                Console.WriteLine(exited ? "  Ended {0} (PID {1})." : "  Could not confirm exit of {0} (PID {1}).",
                    Display(member.Name), member.Id);
                return exited;
            }
        }

        bool CloseWindow(string query, bool canPrompt, bool process)
        {
            if (process && !protectionReady)
            {
                Console.WriteLine("  Unable to read your protected list. Nothing ended.");
                return false;
            }
            var target = PickTarget(process, query, canPrompt);
            if (!canPrompt)
            {
                Console.WriteLine("  Use an interactive console to confirm. Nothing closed.");
                return false;
            }
            if (target == null) return false;
            try
            {
                if (process) return EndProcess(target);
                var result = CloseFamily(target, review =>
                {
                    Accent("  " + Display(review.Heading) + "\n");
                    if (!review.Force) Console.WriteLine("  " + Display(review.WindowTitle));
                    Console.WriteLine("  " + review.Summary);
                    foreach (string line in review.Lines()) Console.WriteLine("    " + Display(line));
                    if (!review.Force && target.IsProtected) Console.WriteLine("  Cleanup protection is on. This is a separate manual close.");
                    Console.WriteLine("  " + Display(review.Warning));
                    Accent(review.Force ? "  Type END to stop the remaining processes, or Enter to leave them > " :
                        "  Ask the app to close? [y/N] > ");
                    return ConfirmClose(Console.ReadLine(), review.Force, target.Id);
                }, message => Console.WriteLine("  " + Display(message))).GetAwaiter().GetResult();
                Console.WriteLine("  " + Display(result.Message));
                return result.Complete;
            }
            catch (Exception ex)
            {
                Console.WriteLine((process ? "  Could not end process. " : "  Could not request close. ") + Display(ex.Message));
                return false;
            }
            finally { nextScan = 0; }
        }

        // Desktop and console releases have distinct signed formats.
        const string Feed = "https://raw.githubusercontent.com/maxplazmc/Ramwell/main/";
        internal static Version Release(byte[] feed, out string digest)
        {
            string[] fields = Encoding.ASCII.GetString(feed).Trim().Split('|');
            if (fields.Length != 4 || fields[0] != "RamwellCMD" ||
                !Regex.IsMatch(fields[1], @"\A\d+\.\d+\.\d+\z") ||
                !Regex.IsMatch(fields[2], @"\A[A-F0-9]{64}\z")) throw new InvalidDataException();
            using (var key = new RSACryptoServiceProvider(new CspParameters(24) { Flags = CspProviderFlags.CreateEphemeralKey }))
            using (var pub = new StreamReader(typeof(Terminal).Assembly.GetManifestResourceStream("publickey")))
            {
                key.FromXmlString(pub.ReadToEnd());
                byte[] message = Encoding.ASCII.GetBytes(string.Join("|", fields.Take(3)));
                if (!key.VerifyData(message, "SHA256", Convert.FromBase64String(fields[3]))) throw new InvalidDataException();
            }
            digest = fields[2];
            return Version.Parse(fields[1]);
        }

        internal static bool CheckHash(byte[] data, string digest)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "") == digest;
        }

        bool UpdateCmd(bool apply, bool canPrompt)
        {
            Console.WriteLine("  Ramwell CMD {0}   Checking GitHub...", version);
            try
            {
                string digest;
                Version latest = Release(Updates.Fetch(new Uri(Feed + "ramwell-cmd-release.txt"), 2048), out digest);
                if (latest <= version) { Console.WriteLine("  No newer CMD version available."); return true; }
                Console.WriteLine("  Verified Ramwell CMD {0} is available.", latest);
                if (!apply || !canPrompt)
                {
                    Console.WriteLine("  Open an interactive Command Prompt and run ramwell update to install.");
                    return true;
                }
                Console.WriteLine(@"  Close other Ramwell CMD sessions. Setup installs to %LOCALAPPDATA%\Programs\Ramwell CMD.");
                Console.WriteLine("  It builds from GitHub and NuGet and adds the command to your user PATH.");
                Accent("  Type UPDATE to exit and start setup, or press Enter to cancel > ");
                if (Console.ReadLine() != "UPDATE") { Console.WriteLine("  Cancelled."); return false; }
                byte[] script = Updates.Fetch(new Uri(Feed + "install.cmd"), 65536);
                if (!CheckHash(script, digest)) throw new InvalidDataException("Installer mismatch. Retry after GitHub refreshes.");
                string folder = Path.Combine(Path.GetTempPath(), "Ramwell-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "install.cmd");
                using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    stream.Write(script, 0, script.Length);
                var start = new ProcessStartInfo(path, "--upgrade") { WorkingDirectory = folder, UseShellExecute = true };
                using (var installer = Process.Start(start)) { if (installer == null) throw new IOException("Setup failed to start."); }
                leaving = true;
                return true;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("  CMD update unavailable. " + Display(ex.Message));
                Console.Error.WriteLine("  Retry later or use the install command at https://github.com/maxplazmc/Ramwell");
                return false;
            }
        }

        internal static Row[] Candidates(IEnumerable<Row> tasks, int? id)
        {
            return tasks.Where(r => r.Suggested && r.Start > 0 && r.Id != self &&
                       !keep.Contains(r.Name) && (!id.HasValue || r.Id == id.Value))
                .OrderByDescending(r => r.Rank).Take(10).ToArray();
        }

        internal static bool Approved(string answer, bool interactive)
        {
            return interactive && string.Equals(answer, "TRIM", StringComparison.Ordinal);
        }

        internal static int ApplySelection(Row[] selected, List<Row> live, Func<Row, bool> trim)
        {
            int accepted = 0;
            foreach (Row original in selected)
            {
                Row latest = live.FirstOrDefault(r => SameTask(original, r));
                if (latest == null || !latest.Suggested || keep.Contains(latest.Name) || !trim(latest)) continue;
                latest.RecordTrim(DateTime.UtcNow);
                accepted++;
            }
            return accepted;
        }

        void Review(bool clean, int? pid, bool canPrompt)
        {
            if (!protectionReady)
            {
                Console.WriteLine("  I couldn't read the protected list. Cleanup is disabled.");
                return;
            }
            var candidates = Candidates(current, pid);
            if (candidates.Length == 0)
            {
                Console.WriteLine("  No matching suggestions. Nothing was changed.");
                if (pid.HasValue) PrintRows(Find(pid.Value.ToString()));
                Console.WriteLine("  Stay in the prompt for at least 45 seconds. Only quiet background tasks of 64 MiB or more qualify.");
                return;
            }
            foreach (Row task in candidates)
                Console.WriteLine("  {0,-24}  PID {1,6}   {2,8:N1} MiB   quiet {3:N0}s",
                    ShortName(task.Name), task.Id, task.MB, (task.Seen - task.QuietSince).TotalSeconds);
            Console.WriteLine("  Sizes show current usage. Reclaimed RAM varies and may reload.");
            if (!clean || !canPrompt)
            {
                Console.WriteLine("  For a personal review type 'clean PID' or 'smart clean' in the live prompt.");
                return;
            }
            Accent("  Type TRIM to approve these tasks. Anything else cancels > ");
            if (!Approved(ReadWithSamples(), canPrompt) || !protectionReady || !ReadProtection())
            {
                Console.WriteLine("  Cancelled. Nothing was trimmed.");
                return;
            }
            // Re-check the original selection. Never substitute newly eligible tasks.
            int accepted = ApplySelection(candidates, current, row => Trim(row, true));
            Console.WriteLine("  Windows accepted {0} trim request(s). Skipped {1}. No apps closed.",
                              accepted, candidates.Length - accepted);
        }

        void Watch()
        {
            if (!interactive) { Status(); return; }
            Console.WriteLine("  Live memory. Press any key to return to the prompt.");
            int frame = 0;
            while (!Console.KeyAvailable)
            {
                Sample();
                Memory m = ReadMemory();
                int x = Math.Abs(frame % 32 - 16);
                string bot = new string(' ', x) + (frame % 2 == 0 ? "[o_o]/" : "\\[o_o]") + new string(' ', 16 - x);
                string line = string.Format("  {0}  {1,3}%   {2:F2} GiB free   {3} ready   {4}s",
                    bot, m.load, m.free / GiB, protectionReady ? Candidates(current, null).Length : 0,
                    (int)clock.Elapsed.TotalSeconds);
                int width = Math.Max(1, Math.Min(Console.WindowWidth - 1, 78));
                if (width < 48) line = string.Format("  [o_o] {0}%   {1:F2} GiB free", m.load, m.free / GiB);
                Accent("\r" + line.PadRight(width).Substring(0, width));
                frame++;
                Thread.Sleep(160);
            }
            Console.ReadKey(true);
            Console.WriteLine();
        }

        internal static string Parse(string request, out string query)
        {
            string text = Regex.Replace(request.Trim(), @"\s+", " ");
            if (text == "/?" || text == "?") text = "help";
            text = text.TrimEnd('?', '!').Trim();
            text = Regex.Replace(text, @"^(?:hey ramwell[, ]+)?(?:can you |could you )?(?:please )?", "", RegexOptions.IgnoreCase);
            query = "";
            switch (text.ToLowerInvariant())
            {
                case "commands": case "-h": case "help": case "--help": case "/": case "": case "hi": case "hello": return "help";
                case "version": case "--version": case "-v": return "version";
                case "update": case "update ramwell": case "update cmd": return "update";
                case "check-update": case "update check": case "check for updates": return "check-update";
                case "specs": case "system": case "hardware": case "my specs": case "pc specs":
                case "show specs": case "show me my specs": case "what are my specs": return "specs";
                case "apps": case "windows": case "open apps": case "list apps": case "show apps": return "apps";
                case "tasks": case "processes": case "list": return "tasks";
                case "trusted": return "trusted";
                case "not trusted": case "untrusted": return "not trusted";
                case "clear": case "cls": return "clear";
                case "close": case "close app": case "close apps": return "close";
                case "end": case "end task": case "end process": case "close process": case "close task": return "end";
                case "exit": case "quit": case "bye": return "exit";
                case "ram": case "memory": case "status": case "how much ram is free":
                case "how much ram do i have": case "how much memory is left": case "how much ram do i have left":
                case "how much ram do i have free": case "how much ram is left": case "how is my ram":
                case "how much ram am i using": case "do i need more ram": case "should i clean my ram": return "status";
                case "top": case "what's using my ram": case "what uses the most ram":
                case "show me the biggest apps": case "what is eating my ram": case "what's eating my ram":
                case "what uses the most memory": case "what's using the most memory": case "top apps":
                case "what is using the most ram": case "what's using the most ram": case "what is using my ram": return "top";
                case "watch": case "live": return "watch";
                case "protected": case "show protected": return "protected";
                case "suggestions": case "suggest": case "what can i clean": case "advisor": return "suggestions";
                case "clean": case "smart clean": case "smart clean my ram": case "clean my ram":
                case "clean ram": case "ai smart clean": case "free up ram": return "clean";
            }
            var m = Regex.Match(text, @"^(close (?:process|task)|end(?: (?:task|process))?|close(?: app)?) (.+)$", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                string action = Regex.IsMatch(m.Groups[1].Value, @"^close(?: app)?$", RegexOptions.IgnoreCase) ? "close" : "end";
                query = m.Groups[2].Value.Trim(' ', '"');
                int pid;
                if (Regex.IsMatch(query, @"^\d+$")) return int.TryParse(query, out pid) && pid > 0 ? action : "unknown";
                return Regex.IsMatch(query, @"^[\p{L}\p{N}_.()\[\] +\-]+$") ? action : "unknown";
            }
            m = Regex.Match(text, @"^(top|clean|smart clean) (\d{1,10})$", RegexOptions.IgnoreCase);
            int number;
            if (m.Success && int.TryParse(m.Groups[2].Value, out number) && number > 0)
            {
                query = number.ToString();
                return text.StartsWith("top ", StringComparison.OrdinalIgnoreCase) ? (number <= 30 ? "top" : "unknown") : "clean";
            }
            m = Regex.Match(text, @"^(?:what does (.+?) do|how much (?:ram|memory) is (.+?) using|why is (.+?) using so much (?:ram|memory))$", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                query = m.Groups.Cast<Group>().Skip(1).First(g => g.Success).Value;
                return "explain";
            }
            m = Regex.Match(text, @"^(find|search|explain|why|what is|what's|tell me about|should i close) (.+)$", RegexOptions.IgnoreCase);
            if (!m.Success) return "unknown";
            query = m.Groups[2].Value.Trim(' ', '"');
            if (query.Length == 0) return "unknown";
            return Regex.IsMatch(text, @"^(find|search) ", RegexOptions.IgnoreCase) ? "find" : "explain";
        }

        internal const string HelpText =
            "  MONITOR\n" +
            "  status          RAM used and available (ram, memory)\n" +
            "  specs           CPU, GPU, RAM modules, drives and OS (hardware, system)\n" +
            "  top [1-30]      Largest apps by combined memory, e.g. top 5\n" +
            "  watch           Live meter, any key to stop (live)\n\n" +
            "  PROCESSES\n" +
            "  apps            Windows you can close (windows, open apps, list apps)\n" +
            "  tasks           All processes by memory (processes, list)\n" +
            "  find NAME|PID   Search by name or number (search)\n" +
            "  explain NAME|PID   Description, label and advice (why, what is)\n" +
            "  close [NAME|PID] Pick an app by number, or try close chrome or close chr.\n" +
            "                  Y asks it to quit. Review any leftovers before typing END.\n" +
            "  end [NAME|PID]  Pick one background process (end task, close process).\n" +
            "                  END stops it immediately. Enter cancels either action.\n" +
            "  protected       Running tasks excluded from cleanup\n" +
            "  trusted         Tasks you labeled Trusted in the desktop app\n" +
            "  not trusted     Tasks you labeled Not trusted (untrusted)\n\n" +
            "  CLEANUP\n" +
            "  suggestions     Preview up to ten quiet tasks (suggest, advisor)\n" +
            "  smart clean     Review suggestions after 45+ seconds (clean)\n" +
            "  clean PID       Review one suggestion. Type TRIM at the prompt.\n\n" +
            "  RAMWELL CMD\n" +
            "  version         Show the running build (-v, --version)\n" +
            "  check-update    Check GitHub only (update check, check for updates)\n" +
            "  update          Review and install a signed CMD update (update cmd)\n" +
            "  clear           Clear the console (cls)\n" +
            "  help            Show all commands (commands, -h, --help, /?, ?)\n" +
            "  exit            Leave the assistant (quit, bye)\n\n" +
            "  Try: what does Chrome do?   should I close it?   what are my specs?\n" +
            "  At the Windows prompt: ramwell specs   ramwell apps   ramwell-uninstall";

        bool Execute(string input, bool canPrompt, bool single = false)
        {
            string query;
            string command = Parse(input, out query);
            switch (command)
            {
                case "help":
                    Accent("  RAMWELL CMD " + version + "\n\n");
                    Console.WriteLine(HelpText);
                    return true;
                case "version": Console.WriteLine("Ramwell CMD " + version); return true;
                case "check-update": case "update": return UpdateCmd(command == "update", canPrompt);
                case "specs": Specs(); return true;
                case "clear": if (interactive) Console.Clear(); return true;
                case "status": Status(); return true;
                case "watch": Watch(); return true;
                case "exit": leaving = true; return true;
                case "unknown":
                    Console.WriteLine("  Unknown command or invalid target. Try top 5, apps, specs or help.");
                    return false;
            }
            if (command == "apps" || command == "close" || command == "end") nextScan = 0;
            Sample();
            switch (command)
            {
                case "apps":
                    Accent("  Windows you can ask to close\n");
                    PrintRows(current.Where(r => r.CanClose), int.MaxValue);
                    Console.WriteLine("  Type 'close' to pick by number, or 'close NAME'.");
                    break;
                case "tasks": PrintRows(current, int.MaxValue); Console.WriteLine("  Type 'end' for background processes or 'close' for apps."); break;
                case "trusted": case "not trusted":
                    PrintRows(current.Where(r => string.Equals(r.Trust, command, StringComparison.OrdinalIgnoreCase)), int.MaxValue);
                    break;
                case "close": case "end": return CloseWindow(query, canPrompt, command == "end");
                case "top": Top(query == "" ? 8 : Math.Min(int.Parse(query), 30)); break;
                case "find": PrintRows(Find(query)); break;
                case "explain": Explain(query); break;
                case "protected":
                    if (protectionReady) PrintRows(current.Where(r => r.IsProtected), int.MaxValue);
                    else Console.WriteLine("  Unable to read the protected list.");
                    break;
                case "suggestions": case "clean":
                    Review(command == "clean", query == "" ? (int?)null : int.Parse(query), canPrompt && !single);
                    break;
            }
            return true;
        }
    }
}
