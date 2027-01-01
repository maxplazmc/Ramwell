using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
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
        bool protectionReady;
        string lastApp;
        List<Row> current = new List<Row>();
        readonly bool interactive = !Console.IsInputRedirected && !Console.IsOutputRedirected;

        internal int Run(string[] args)
        {
            if (args.Length != 0)
                return Execute(string.Join(" ", args), false) ? 0 : 2;

            Accent("  [o_o]  RAMWELL  /  CMD     Local memory assistant\n");
            Status();
            Console.WriteLine("  Ask 'what uses the most RAM?' or 'what is chrome?'");
            Console.WriteLine("  watch   |   suggestions   |   smart clean   |   help   |   exit");
            Console.WriteLine("  Learning in this session. Smart Clean needs at least 45 quiet seconds.");
            Sample();
            while (true)
            {
                if (interactive) Accent("\n  ramwell > ");
                string input = ReadWithSamples();
                if (input == null) return 0;
                string request = input.Trim();
                if (request.Length == 0) continue;
                if (Regex.IsMatch(request, @"^(quit|exit|bye)$", RegexOptions.IgnoreCase)) return 0;
                Execute(request, interactive);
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
            current = Merge(current, Scan(), DateTime.UtcNow);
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

        static void PrintRows(IEnumerable<Row> source)
        {
            var matches = source.OrderByDescending(r => r.MB).ToArray();
            if (matches.Length == 0) { Console.WriteLine("  No matching tasks."); return; }
            Console.WriteLine("      PID  Process                         MiB  State");
            foreach (Row row in matches.Take(20))
                Console.WriteLine("  {0,7}  {1,-24}  {2,9:N1}  {3}", row.Id, ShortName(row.Name), row.MB,
                    row.Eligible ? row.Score : row.State);
            if (matches.Length > 20) Console.WriteLine("  Showing 20 of {0}. Narrow your search.", matches.Length);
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
            var matches = Find(query).OrderByDescending(r => r.MB).ToArray();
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
                Console.WriteLine("  {0} matches, {1:N1} MiB combined. Showing the largest process.", matches.Length, matches.Sum(r => r.MB));
            Console.WriteLine("  {0}  /  PID {1}  /  {2:N1} MiB  /  {3}", Display(task.Name), task.Id, task.MB, task.State);
            Console.WriteLine("  " + Display(DescribeLocal(task.Name, task.ImagePath)));
            bool optional;
            Console.WriteLine("  " + Display(CloseAdvice(task, out optional)));
            if (task.Eligible) Console.WriteLine("  " + Display(task.Why));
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
            string text = Regex.Replace(request.Trim().TrimEnd('?', '!'), @"\s+", " ").Trim();
            text = Regex.Replace(text, @"^(?:hey ramwell[, ]+)?(?:can you |could you )?(?:please )?", "", RegexOptions.IgnoreCase);
            query = "";
            switch (text.ToLowerInvariant())
            {
                case "help": case "--help": case "/": case "": case "hi": case "hello": return "help";
                case "exit": case "quit": case "bye": return "exit";
                case "ram": case "memory": case "status": case "how much ram is free":
                case "how much ram do i have": case "how much memory is left": case "how much ram do i have left":
                case "how much ram do i have free": case "how much ram is left": case "how is my ram":
                case "how much ram am i using": case "do i need more ram": case "should i clean my ram": return "status";
                case "top": case "apps": case "what's using my ram": case "what uses the most ram":
                case "show me the biggest apps": case "what is eating my ram": case "what's eating my ram":
                case "what uses the most memory": case "what's using the most memory": case "top apps":
                case "what is using the most ram": case "what's using the most ram": case "what is using my ram": return "top";
                case "watch": case "live": return "watch";
                case "protected": case "show protected": return "protected";
                case "suggestions": case "suggest": case "what can i clean": case "advisor": return "suggestions";
                case "clean": case "smart clean": case "smart clean my ram": case "clean my ram":
                case "clean ram": case "ai smart clean": case "free up ram": return "clean";
            }
            var m = Regex.Match(text, @"^(top|clean|smart clean) (\d{1,10})$", RegexOptions.IgnoreCase);
            int number;
            if (m.Success && int.TryParse(m.Groups[2].Value, out number) && number > 0)
            {
                query = number.ToString();
                return text.StartsWith("top ", StringComparison.OrdinalIgnoreCase) ? "top" : "clean";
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

        bool Execute(string input, bool canPrompt)
        {
            string query;
            string command = Parse(input, out query);
            switch (command)
            {
                case "help":
                    Console.WriteLine("  status             Physical RAM and advice\n" +
                                      "  top [1-30]         Biggest apps by combined working set\n" +
                                      "  find NAME or PID   Show matching processes\n" +
                                      "  explain NAME       Local description and advice. A PID works too.\n" +
                                      "  protected          Show running protected tasks\n" +
                                      "  watch              Live meter and walking companion\n" +
                                      "  suggestions        Preview the local advisor's top ten picks\n" +
                                      "  smart clean        Review those picks, then confirm or cancel\n" +
                                      "  clean PID          Review one suggested process\n" +
                                      "  exit               Stop monitoring and leave the assistant");
                    return true;
                case "status": Status(); return true;
                case "watch": Watch(); return true;
                case "exit": return true;
                case "unknown":
                    Console.WriteLine("  I only understand local Ramwell requests. Type help for examples.");
                    return false;
            }
            Sample();
            switch (command)
            {
                case "top": Top(query == "" ? 8 : Math.Min(int.Parse(query), 30)); break;
                case "find": PrintRows(Find(query)); break;
                case "explain": Explain(query); break;
                case "protected":
                    if (protectionReady) PrintRows(current.Where(r => r.IsProtected));
                    else Console.WriteLine("  Unable to read the protected list.");
                    break;
                case "suggestions": case "clean":
                    Review(command == "clean", query == "" ? (int?)null : int.Parse(query), canPrompt);
                    break;
            }
            return true;
        }
    }
}
