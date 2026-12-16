using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using Microsoft.Win32;

namespace ServiceDeskWpf;

internal record Ticket(int Id, string Item, string Owner, DateTime Due, string Status);

internal static class TestData
{
    public static List<Ticket> Create(DateTime today) =>
    [
        new Ticket(101, "Съёмка А", "Фотограф А", today.AddDays(-2), "Открыта"),
        new Ticket(102, "Съёмка Б", "Фотограф Б", today.AddDays(-1), "Завершена")
    ];

    public static int CountOverdue(IEnumerable<Ticket> tickets, DateTime today) =>
        tickets.Count(t => t.Status != "Завершена" && t.Due.Date < today.Date);
}

public partial class MainWindow : Window
{
    private List<Ticket> tickets = new();
    private DateTime CheckDate => ControlDate.SelectedDate!.Value.Date;

    public MainWindow(string? demoPath = null, DateTime? checkDate = null)
    {
        InitializeComponent();
        ControlDate.SelectedDate = checkDate ?? new DateTime(2026, 10, 1);
        if (demoPath != null) Loaded += (_, _) =>
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,
                new Action(() => LoadCsv(demoPath)));
    }

    private void ControlDate_Changed(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (ControlDate.SelectedDate is null)
            ControlDate.SelectedDate = new DateTime(2026, 10, 1);
        if (tickets.Count > 0)
            StatusText.Text = $"Контрольная дата {CheckDate:dd.MM.yyyy}. Нажмите «Просрочено» для пересчёта.";
    }

    private void LoadTestData_Click(object sender, RoutedEventArgs e) => LoadTestData();

    private void LoadTestData()
    {
        if (CheckDate < DateTime.MinValue.AddDays(2))
        {
            StatusText.Text = "Для встроенных заказов нужна дата не ранее 03.01.0001. Список сохранён.";
            return;
        }
        tickets = TestData.Create(CheckDate);
        TicketsGrid.ItemsSource = tickets.ToList();
        StatusText.Text = $"Тестовых записей: {tickets.Count}";
    }

    private void OpenCsv_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "CSV (*.csv)|*.csv" };
        if (dialog.ShowDialog() == true) LoadCsv(dialog.FileName);
    }

    private void LoadCsv(string path)
    {
        try
        {
            var result = FlexibleHeader.IsChecked == true
                ? HeaderExchange.Read(path)
                : CsvStore.Read(path);
            tickets = result.Rows;
            TicketsGrid.ItemsSource = tickets.ToList();
            StatusText.Text = $"{Path.GetFileName(path)}    •    Принято {tickets.Count}, пропущено {result.Warnings.Count}";
            if (result.Warnings.Count > 0) StatusText.Text += Environment.NewLine + string.Join(Environment.NewLine, result.Warnings);
        }
        catch (Exception ex) { StatusText.Text = $"{Path.GetFileName(path)}    •    {ex.Message} Список сохранён ({tickets.Count})."; }
    }

    private void SaveCsv_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "export.csv" };
        if (dialog.ShowDialog() != true) return;
        SaveCsv(dialog.FileName);
    }

    private void SaveCsv(string path)
    {
        try { CsvStore.Write(path, tickets); StatusText.Text = $"Сохранено записей: {tickets.Count} в {Path.GetFileName(path)}. Порядок полей: {CsvStore.Header}"; }
        catch (Exception ex) { StatusText.Text = ex.Message; }
    }

    private void Operator_Click(object sender, RoutedEventArgs e)
    {
        var selected = OperatorView.Select(tickets);
        TicketsGrid.ItemsSource = selected;
        StatusText.Text = $"Фотограф А    •    Показано {selected.Count} из {tickets.Count}. Экспорт сохранит весь журнал.";
    }

    private void All_Click(object sender, RoutedEventArgs e)
    {
        TicketsGrid.ItemsSource = tickets.ToList();
        StatusText.Text = $"Полный список    •    Записей: {tickets.Count}";
    }

    private void CountOverdue_Click(object sender, RoutedEventArgs e) =>
        StatusText.Text = $"На {CheckDate:dd.MM.yyyy} просрочено во всём журнале: {CsvStore.CountOverdue(tickets, CheckDate)}. Учитываются только открытые заказы.";
}
