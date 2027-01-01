using System;
using System.Collections.Generic;
using System.Linq;
using Shell = Program.Terminal;

// Use simulated tasks and a recording callback. These tests never trim live RAM.
static class TerminalTests
{
    static void Assert(bool condition, string label)
    {
        if (!condition) throw new Exception(label);
        Console.WriteLine("PASS  " + label);
    }

    static Row Fake(int id, long start)
    {
        return new Row { Id = id, Start = start, State = "Background", ImagePath = @"C:\Example\Idle.exe",
                         Name = "IdleTest", MB = 128, Cpu = 0, IO = 0 };
    }

    [STAThread]
    static void Main()
    {
        string q;
        foreach (var cmd in new[] { "apps", "close", "end", "status", "top", "tasks", "specs", "watch", "protected", "trusted",
            "not trusted", "suggestions", "clean", "help", "clear", "version", "check-update", "update", "exit" })
            Assert(Shell.Parse(cmd, out q) == cmd && Shell.HelpText.Contains(cmd), "help and dispatch " + cmd);
        Assert(Shell.Parse("What are my specs?", out q)=="specs" && Shell.Parse("/?", out q)=="help" &&
               Shell.Parse("update check", out q)=="check-update", "command aliases");
        Assert(Shell.Parse("close \"Lunar Client.exe\"", out q)=="close" && q=="Lunar Client.exe" &&
               Shell.Parse("should I close Chrome?", out q)=="explain", "close vs advice");
        Assert(Shell.Parse("end task 8234",out q)=="end" && q=="8234" &&
            Shell.Parse("close process",out q)=="end" && q=="" &&
            Shell.Parse("close process Example.exe",out q)=="end" && q=="Example.exe" &&
            Shell.Parse("close app",out q)=="close" && q=="", "app and process menus");
        Assert(new[] {"close 0","close 99999999999","close a & b","close *","end 0","end 99999999999",
            "close process *","end a | b","top 31","update https://example.invalid"}
               .All(x=>Shell.Parse(x,out q)=="unknown"), "invalid actions");
        var a=Fake(888881,10);
        a.UserApp=a.HasWindow=true; a.State="Window open";
        var b=Fake(888882,11);
        b.UserApp=b.HasWindow=true; b.State="Protected";
        var sample=new[]{a,b,Fake(888883,12)};
        bool exact;
        b.MB=256;
        var apps=Shell.Targets(sample,false);
        Assert(apps.Length==2 && apps[0]==b && Shell.Matches(apps,"idletest.exe",out exact).Length==2 && exact &&
               Shell.Matches(apps,"idle",out exact).Length==2 && !exact &&
               Shell.Matches(apps,"888882",out exact).Single()==b && exact && !Shell.Matches(apps,"888883",out exact).Any(),
               "app order, exact vs partial matches and helper PIDs");
        a.Name="Idle";
        Assert(Shell.Matches(apps,"idle",out exact).Single()==a && exact, "exact match takes priority");
        sample[2].UserApp=true;
        Assert(Shell.Targets(sample,true).Single()==sample[2], "separate task menu excludes app windows");
        foreach (string blocked in new[]{"Reserved","Protected","Window open","Same name"}) {
            sample[2].State=blocked;
            Assert(!Shell.Targets(sample,true).Any(),blocked+" excluded from end menu");
        }
        sample[2].State="Background";sample[2].ImagePath=null;
        Assert(!Shell.CanEnd(sample[2]),"unverified process excluded");
        Assert(Shell.ConfirmClose("y",false,10) && Shell.ConfirmClose("YES",false,10) &&
            Shell.ConfirmClose("CLOSE 10",false,10) && !Shell.ConfirmClose("CLOSE 11",false,10) &&
            !Shell.ConfirmClose("END",false,10), "normal close confirmation");
        Assert(Shell.ConfirmClose("end",true,10) && Shell.ConfirmClose("END 10",true,10) &&
            new[]{null,"","y","yes","1","END 11","CLOSE 10"}.All(x=>!Shell.ConfirmClose(x,true,10)) &&
            !Shell.ConfirmClose(null,false,10) && !Shell.ConfirmClose("",false,10), "separate force prompt, default cancel");
        b.UserApp=false; a.Start=0;
        Assert(!Shell.Targets(sample,false).Any(), "unverified windows excluded");
        Assert(Program.ComponentText("PartNumber","0x4142434420")=="ABCD" &&
               Program.ComponentText("PartNumber","0x41424300")=="0x41424300", "readable memory part numbers");
        string digest;
        foreach (var bad in new[]{"Ramwell|9.9.9|X","RamwellCMD|9.9.9|"+new string('0',64)+"|"+Convert.ToBase64String(new byte[256])})
        {
            bool refused=false;
            try { Shell.Release(System.Text.Encoding.ASCII.GetBytes(bad),out digest); }
            catch(System.IO.InvalidDataException) { refused=true; }
            catch(System.Security.Cryptography.CryptographicException) { refused=true; }
            Assert(refused,"invalid or wrong-edition release rejected");
        }
        var installer=System.Text.Encoding.ASCII.GetBytes("Test file");
        using(var hash=System.Security.Cryptography.SHA256.Create())
            digest=BitConverter.ToString(hash.ComputeHash(installer)).Replace("-","");
        Assert(Shell.CheckHash(installer,digest),"matching installer accepted");
        installer[0]^=1;
        Assert(!Shell.CheckHash(installer,digest),"modified installer rejected");
        Assert(Shell.Parse("What's using my RAM?", out q) == "top", "usage question");
        Assert(Shell.Parse("What does Lunar Client do?", out q) == "explain" && q == "Lunar Client", "multi-word names");
        Assert(Shell.Parse("How much memory is Chrome using?", out q) == "explain" && q == "Chrome", "app memory question");
        Assert(Shell.Parse("Can you clean my RAM?", out q) == "clean", "review request");
        Assert(Shell.Parse("should I clean my RAM?", out q) == "status", "advice stays read-only");
        Assert(Shell.Parse("clean 8240", out q) == "clean" && q == "8240", "specific PID");
        Assert(new[] { "TRIM", "clean 0", "clean -1", "clean 99999999999", "clean & exit", "start calc" }
            .All(x => Shell.Parse(x, out q) == "unknown"), "invalid targets and shell text rejected");
        Assert(!Shell.Approved("TRIM", false) && !Shell.Approved(null, true) && !Shell.Approved("yes", true) &&
               !Shell.Approved("trim", true) && Shell.Approved("TRIM", true), "interactive confirmation only");

        var time = DateTime.UtcNow.AddMinutes(-1);
        var tasks = new List<Row>();
        for (int i = 0; i < 16; i++)
        {
            tasks = Shell.Merge(tasks, new[] { Fake(777777, 10) }, time.AddSeconds(3 * i));
            if (i < 15 && Shell.Candidates(tasks, null).Any()) throw new Exception("Early suggestion");
        }
        Row[] selected = Shell.Candidates(tasks, 777777);
        Assert(selected.Length == 1 && Shell.Candidates(tasks, 12).Length == 0, "quiet window and PID filter");
        var original = selected[0];
        var changed = Shell.Merge(tasks, new[] { Fake(777777, 11) }, time.AddSeconds(48));
        Assert(changed.Single().Streak == 0, "recycled PID resets learning");
        var decoy = Fake(777778, 12);
        decoy.Seen = DateTime.UtcNow;
        decoy.Streak = 30;
        decoy.Stable = 30;
        changed.Add(decoy);
        var calls = new List<int>();
        Func<Row, bool> record = row => { calls.Add(row.Id); return true; };
        Assert(decoy.Suggested && Shell.ApplySelection(selected, changed, record) == 0 && calls.Count == 0,
               "no substitution after task changes");
        foreach (var blocked in new[] { "Protected", "Window open", "App open", "Reserved", "Same name" })
        {
            original.State = blocked;
            Assert(!Shell.Candidates(tasks, null).Any() && Shell.ApplySelection(selected, tasks, record) == 0,
                   blocked + " cannot be trimmed");
        }
        original.State = "Background";
        Assert(Shell.ApplySelection(selected, tasks, record) == 1 && calls.SequenceEqual(new[] { 777777 }) &&
               !original.Suggested, "one simulated trim and cooldown");
    }
}
