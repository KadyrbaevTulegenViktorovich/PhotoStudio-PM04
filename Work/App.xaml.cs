using System.IO;
using System.Windows;
using System.Globalization;

namespace ServiceDeskWpf;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var args = e.Args.ToList();
        var checkDate = new DateTime(2026, 10, 1);
        int dateIndex = args.IndexOf("--date");
        if (dateIndex >= 0)
        {
            if (dateIndex + 1 >= args.Count || !DateTime.TryParseExact(args[dateIndex + 1],
                "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out checkDate))
            {
                MessageBox.Show("Параметр --date требует дату yyyy-MM-dd", "Ошибка даты");
                Shutdown(2);
                return;
            }
            args.RemoveRange(dateIndex, 2);
        }
        bool byName = args.Remove("--by-name");
        var runArgs = args.ToArray();
        if (runArgs.Length == 2 && runArgs[0] == "--self-test")
        {
            if (Console.IsOutputRedirected || Console.IsErrorRedirected) Console.OutputEncoding = new System.Text.UTF8Encoding(false);
            try
            {
                var result = byName ? HeaderExchange.Read(runArgs[1]) : CsvStore.Read(runArgs[1]);
                foreach (var warning in result.Warnings) Console.WriteLine(warning);
                var rows = result.Rows;
                var target = Path.GetTempFileName();
                try
                {
                    CsvStore.Write(target, rows);
                    Console.WriteLine($"overdue-as-counted={CsvStore.CountOverdue(rows, checkDate)}");
                    Console.WriteLine($"export-header={File.ReadLines(target).First()}");
                    var check = CsvStore.Read(target);
                    if (check.Warnings.Count != 0 || !check.Rows.SequenceEqual(rows))
                        throw new InvalidDataException("После экспорта изменились данные.");
                    Console.WriteLine($"roundtrip-ok={rows.Count}");
                }
                finally { File.Delete(target); }
                Shutdown(0);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Ошибка проверки: {ex.Message}");
                Shutdown(1);
            }
            return;
        }
        new MainWindow(runArgs.Length == 2 && runArgs[0] == "--demo" ? runArgs[1] : null, checkDate).Show();
    }
}
