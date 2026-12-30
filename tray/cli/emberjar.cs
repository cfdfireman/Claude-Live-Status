// emberjar: runs a command with a credential from the vault. It never gets the credential itself: it tells the tray app which command, the person
// allows it there, the tray app runs it and passes on what it prints. Built with the compiler that comes with Windows, so in its old C#.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Security.Principal;
using System.Text;
using System.Threading;

[assembly: AssemblyTitle("Emberjar")]
[assembly: AssemblyDescription("Runs a command with a credential from your Emberjar vault")]

static class Program
{
    const int Refused = 125;
    static readonly object Own = new object();

    static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        var names = new List<string>();
        var why = "";
        var at = 1;
        if (args.Length == 1 && args[0] == "list") return Go('L', new string[0]);
        if (args.Length == 0 || args[0] != "run") return Help(args.Length == 0 || args[0] == "help" || args[0] == "--help" || args[0] == "-h" ? 0 : Refused);
        for (; at < args.Length && args[at] != "--"; at++)
        {
            if (args[at] == "--with" && at + 1 < args.Length) names.AddRange(args[++at].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            else if (args[at] == "--why" && at + 1 < args.Length) why = args[++at];
            // Some shells swallow the two dashes: then the command begins with the first word that is no option.
            else if (names.Count > 0 && !args[at].StartsWith("-")) { at--; break; }
            else return Help(Refused);
        }
        at++;
        if (names.Count == 0 || at >= args.Length) return Help(Refused);
        var all = new List<string> { Environment.CurrentDirectory, why, names.Count.ToString() };
        all.AddRange(names);
        for (; at < args.Length; at++) all.Add(args[at]);
        return Go('R', all.ToArray());
    }

    static int Help(int code)
    {
        (code == 0 ? Console.Out : Console.Error).WriteLine(@"Runs a command with a credential from your Emberjar vault. The person at this PC is asked first.

  emberjar list
      which credentials there are, by name
  emberjar run --with <name> [--with <name>] [--why ""what for""] -- <program> [arguments]
      The program finds each credential in its environment variable. In what it prints, the credential is hidden.

The exit code is that of the program, or 125 if it was not run.");
        return code;
    }

    static int Go(char kind, string[] said)
    {
        var me = WindowsIdentity.GetCurrent().User;
        var name = Environment.GetEnvironmentVariable("EMBERJAR_PIPE") ?? "emberjar-" + me.Value;
        using (var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous))
        {
            try { pipe.Connect(3000); }
            catch (Exception e)
            {
                if (!(e is TimeoutException || e is IOException || e is UnauthorizedAccessException)) throw;
                if (e is UnauthorizedAccessException) Console.Error.WriteLine("emberjar: The tray app can't be reached from here, as it was started as administrator. Quit it and start it from the Start menu.");
                else Console.Error.WriteLine("emberjar: The tray app does not answer. It has to run, with this PC in the vault: right-click its icon and choose Credentials.");
                return Refused;
            }
            // Someone else's program could wait at that name.
            if (!me.Equals(pipe.GetAccessControl().GetOwner(typeof(SecurityIdentifier)))) { Console.Error.WriteLine("emberjar: Something else than the tray app answered."); return Refused; }
            var body = new MemoryStream();
            var w = new BinaryWriter(body, new UTF8Encoding(false));
            w.Write(said.Length);
            foreach (var s in said) w.Write(s);
            Send(pipe, kind, body.ToArray(), (int)body.Length);
            if (kind == 'R') new Thread(delegate() { Input(pipe); }) { IsBackground = true }.Start();
            using (var good = Console.OpenStandardOutput()) using (var bad = Console.OpenStandardError())
                try
                {
                    var r = new BinaryReader(pipe);
                    while (true)
                    {
                        var k = (char)r.ReadByte();
                        var part = r.ReadBytes(r.ReadInt32());
                        if (k == 'O') { good.Write(part, 0, part.Length); good.Flush(); }
                        else if (k == 'X') { bad.Write(part, 0, part.Length); bad.Flush(); }
                        else if (k == 'M') { Console.Error.WriteLine("emberjar: " + Encoding.UTF8.GetString(part)); }
                        else if (k == 'Q') return BitConverter.ToInt32(part, 0);
                    }
                }
                catch (IOException) { Console.Error.WriteLine("emberjar: The tray app has gone away."); return Refused; }
        }
    }

    static void Input(Stream pipe)
    {
        try
        {
            using (var from = Console.OpenStandardInput())
            {
                var part = new byte[16384];
                for (int n; (n = from.Read(part, 0, part.Length)) > 0;) Send(pipe, 'I', part, n);
            }
            Send(pipe, 'E', new byte[0], 0);
        }
        catch (IOException) { }
        catch (ObjectDisposedException) { }
    }

    static void Send(Stream pipe, char kind, byte[] body, int length)
    {
        var whole = new byte[5 + length];
        whole[0] = (byte)kind;
        BitConverter.GetBytes(length).CopyTo(whole, 1);
        Buffer.BlockCopy(body, 0, whole, 5, length);
        lock (Own) { pipe.Write(whole, 0, whole.Length); pipe.Flush(); }
    }
}
