using System;
using System.IO;
using System.Text;

namespace ConsoleApplication;

static class Program
{
    static int Main(string[] args)
    {
        TryConfigureConsoleEncoding();
        return Cli.Run(args, Console.In, Console.Out, Console.Error,
            Environment.GetEnvironmentVariable);
    }

    private static void TryConfigureConsoleEncoding()
    {
        try
        {
            Console.InputEncoding = new UTF8Encoding(false, true);
            Console.OutputEncoding = new UTF8Encoding(false);
        }
        catch (IOException)
        {
            // No console is attached; redirected streams are still usable.
        }
    }
}
