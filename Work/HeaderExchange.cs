using System.IO;
using System.Text;

namespace ServiceDeskWpf;

// Адаптер из раздела 3.14 ПМ.04. Причину несовместимости указываем для каждого заголовка.
internal static class HeaderExchange
{
    private static readonly string[] Columns = ["Id", "Item", "Owner", "Due", "Status"];

    private static string[] ReadLines(string path)
    {
        using var reader = new StreamReader(path, new UTF8Encoding(false, true), false);
        var lines = new List<string>();
        while (reader.ReadLine() is string line) lines.Add(line);
        return lines.ToArray();
    }

    public static ReadResult Read(string path)
    {
        var lines = ReadLines(path);
        if (lines.Length == 0 || string.IsNullOrEmpty(lines[0])) throw new InvalidDataException("Пустой файл. Нет заголовка CSV.");
        var header = lines[0].TrimStart('\uFEFF').Split(';');
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in header)
        {
            if (!Columns.Contains(name, StringComparer.Ordinal))
                throw new InvalidDataException($"Неизвестный столбец «{name}».");
            if (!seen.Add(name)) throw new InvalidDataException($"Столбец {name} повторяется.");
        }
        foreach (var name in Columns)
            if (!seen.Contains(name)) throw new InvalidDataException($"Нет столбца {name}.");
        var order = Columns.Select(name => Array.IndexOf(header, name)).ToArray();
        var normalized = new List<string> { string.Join(';', Columns) };
        foreach (var line in lines.Skip(1))
        {
            if (string.IsNullOrWhiteSpace(line)) { normalized.Add(line); continue; }
            var cells = line.Split(';');
            // Сохраняем номер физической строки для предупреждений строгого режима.
            normalized.Add(cells.Length == Columns.Length ? string.Join(';', order.Select(i => cells[i])) : line);
        }
        var temp = Path.GetTempFileName();
        try { File.WriteAllLines(temp, normalized, Encoding.UTF8); return CsvStore.Read(temp); }
        finally { File.Delete(temp); }
    }
}
