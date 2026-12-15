using System.Globalization;
using System.IO;
using System.Text;
namespace ServiceDeskWpf;

internal record ImportResult(List<Ticket> Rows, List<string> Warnings);
internal static class OperatorView
{
    public static List<Ticket> Select(IEnumerable<Ticket> rows) =>
        rows.Where(x => x.Owner == "Фотограф А").OrderBy(x => x.Id).ToList();
}

internal static class CsvStore
{
    public const string Header = "Id;Item;Owner;Due;Status";
    static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
    static readonly UTF8Encoding Utf8 = new(false, true);

    static int[] Map(string? header, bool byName)
    {
        if (string.IsNullOrEmpty(header)) throw new InvalidDataException("Пустой файл. Нет заголовка CSV.");
        if (!byName && header != Header)
            throw new InvalidDataException("Ожидается " + Header + ". Проверьте порядок или включите режим «По именам».");
        var keys = Header.Split(';');
        var columns = header.Split(';');
        var seen = new HashSet<string>();
        foreach (var name in columns)
        {
            if (!keys.Contains(name)) throw new InvalidDataException($"Неизвестный столбец «{name}».");
            if (!seen.Add(name)) throw new InvalidDataException($"Столбец {name} повторяется.");
        }
        foreach (var name in keys)
            if (!seen.Contains(name)) throw new InvalidDataException($"Нет столбца {name}.");
        return keys.Select(k => Array.IndexOf(columns,k)).ToArray();
    }

    public static ImportResult Read(string path, bool byName = false)
    {
        var rows = new List<Ticket>();
        var warnings = new List<string>();
        using var input = new StreamReader(path, Utf8, false);
        var map = Map(input.ReadLine()?.TrimStart('\uFEFF'), byName);
        int n = 1;
        while (input.ReadLine() is string line)
        {
            n++;
            var raw = line.Split(';');
            void Skip(string reason) => warnings.Add($"Строка {n}. {reason}");
            if (raw.Length != 5) { Skip($"Ожидалось 5 полей, получено {raw.Length}."); continue; }
            var c = map.Select(i => raw[i]).ToArray();
            if (!int.TryParse(c[0], NumberStyles.Integer, Culture, out int id)) Skip("Id должен быть целым числом.");
            else if (string.IsNullOrWhiteSpace(c[1])) Skip("Не указана съёмка (Item).");
            else if (string.IsNullOrWhiteSpace(c[2])) Skip("Не указан фотограф (Owner).");
            else if (!DateTime.TryParseExact(c[3], "dd.MM.yyyy", Culture, DateTimeStyles.None, out var date))
                Skip("Некорректная дата. Нужен формат дд.ММ.гггг.");
            else if (c[4] is not ("Открыта" or "Завершена")) Skip("Недопустимый статус.");
            else rows.Add(new(id,c[1],c[2],date,c[4]));
        }
        return new(rows,warnings);
    }

    public static void Write(string path, IEnumerable<Ticket> rows)
    {
        var lines = new List<string> { Header };
        foreach (var t in rows)
        {
            if (new[]{t.Item,t.Owner}.Any(x=>string.IsNullOrWhiteSpace(x) || x.IndexOfAny([';','\r','\n'])>=0))
                throw new InvalidDataException("Заполните съёмку и фотографа без точки с запятой и переноса строки.");
            if (t.Status is not ("Открыта" or "Завершена")) throw new InvalidDataException("Недопустимый статус.");
            lines.Add(FormattableString.Invariant($"{t.Id};{t.Item};{t.Owner};{t.Due:dd.MM.yyyy};{t.Status}"));
        }
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllLines(temp, lines, Utf8); File.Move(temp,path,true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    public static int CountOverdue(IEnumerable<Ticket> rows, DateTime today) =>
        rows.Count(t => t.Status == "Открыта" && t.Due.Date < today.Date);
}
