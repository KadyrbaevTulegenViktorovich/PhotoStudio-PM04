using ServiceDeskWpf;
using System.IO;
using System.Windows.Controls;

class Program
{
    [STAThread] static void Main(string[] args)
    {
        var dir = args.Length > 0 ? args[0] : "data";
        string PathOf(string name) => Path.Combine(dir, name + ".csv");
        var day = new DateTime(2026,10,1);
        var temp = Path.GetTempFileName();
        int n = 0;
        void Check(string name, bool pass)
        {
            Console.WriteLine($"{++n:00}  {(pass ? "OK" : "FAIL")}  {name}");
            if (!pass) throw new Exception(name);
        }
        try
        {
            var rows = CsvStore.Read(PathOf("variant-check-13")).Rows;
            Check("Контрольный набор, шесть заказов",rows.Count == 6);
            var view = OperatorView.Select(rows.AsEnumerable().Reverse());
            Check("Обратный порядок на входе, выборка 1301, 1303, 1304",
                view.Select(t=>t.Id).SequenceEqual(new[]{1301,1303,1304}));
            Check("Завершённый заказ фотографа А остаётся в выборке",
                OperatorView.Select([rows[0] with {Status="Завершена"}]).Count==1);
            Check("Просрочены 1301, 1303 и 1305",rows.Where(x=>CsvStore.CountOverdue([x],day)>0)
                .Select(x=>x.Id).SequenceEqual(new[]{1301,1303,1305}));
            Check("Завершённый заказ исключён из просрочки",CsvStore.CountOverdue([rows[1]],day)==0);
            Check("Срок сегодня и завтра", CsvStore.CountOverdue([rows[3],rows[5]],day)==0);
            Check("Исходный сценарий",CsvStore.CountOverdue(TestData.Create(day),day)==1);
            var result=CsvStore.Read(PathOf("variant-13"));
            Check("D1, две записи и строка 4",result.Rows.Count==2 && result.Warnings.Single().StartsWith("Строка 4."));
            Check("D3, одна просрочка",CsvStore.CountOverdue(result.Rows,day)==1);
            var reordered=CsvStore.Read(PathOf("variant-reordered-13"),true).Rows;
            Check("Перестановка, равны все пять полей",rows.SequenceEqual(reordered));
            CsvStore.Write(temp,reordered);
            Check("D2, строгий повторный импорт",File.ReadLines(temp).First()==CsvStore.Header &&
                CsvStore.Read(temp).Rows.SequenceEqual(rows));
            var mid=CsvStore.Read(PathOf("variant-middle-error-13"),true);
            Check("Пропуск строки 4 и продолжение",mid.Rows.SequenceEqual(rows.Where(t=>t.Id!=1303))
                && mid.Warnings.Single().StartsWith("Строка 4."));
            foreach(var pair in new[]{("bad-id","Id"),("bad-date","дата"),("empty-item","Item"),
                ("empty-owner","Owner"),("bad-status","статус"),("extra","полей")})
            {
                var r=CsvStore.Read(PathOf(pair.Item1));
                Check(pair.Item1+" / строка 2",r.Rows.Count==0 && r.Warnings.Single().StartsWith("Строка 2.")
                    && r.Warnings[0].Contains(pair.Item2));
            }
            Check("Только заголовок",CsvStore.Read(PathOf("header")).Rows.Count==0);
            foreach(string ch in new[]{";","\n","\r"})
            {
                File.WriteAllText(temp,"backup");
                try { CsvStore.Write(temp,[rows[0] with {Item="А"+ch+"Б"}]); throw new Exception(); }
                catch(InvalidDataException){Check("Отказ до записи, код символа "+(int)ch[0],File.ReadAllText(temp)=="backup");}
            }
            var window=new MainWindow();
            var grid=(DataGrid)window.FindName("TicketsGrid");
            void Run(string method,params object[] pars)=>typeof(MainWindow).GetMethod(method,
                System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.Invoke(window,pars);
            Run("LoadCsv",PathOf("variant-check-13"));
            Run("Operator_Click",window,new System.Windows.RoutedEventArgs());
            Run("SaveCsv",temp);
            Check("При фильтре видны три заказа, экспортированы все шесть",grid.Items.Count==3 &&
                CsvStore.Read(temp).Rows.SequenceEqual(rows));
            Run("All_Click",window,new System.Windows.RoutedEventArgs());
            foreach(string name in new[]{"variant-reordered-13","variant-bad-header-13","unknown","missing","empty","absent"})
            {
                ((CheckBox)window.FindName("ByName")).IsChecked=name!="variant-reordered-13";
                Run("LoadCsv",PathOf(name));
                Check(name+" / отказ сохраняет список",grid.Items.Cast<Ticket>().SequenceEqual(rows) &&
                    ((TextBlock)window.FindName("StatusText")).Text.Contains("Список сохранён"));
            }
            // Проверяем содержимое модели, а не только ранее показанные строки таблицы.
            Run("SaveCsv",temp);
            Check("Экспорт после отказов сохраняет все поля", CsvStore.Read(temp).Rows.SequenceEqual(rows));
            foreach (string name in new[]{"unknown","missing","variant-bad-header-13"})
            {
                var text = File.ReadAllLines(PathOf(name));
                var original = File.ReadAllLines(PathOf("variant-reordered-13"));
                bool sameInput = name switch
                {
                    "unknown" => text.SequenceEqual(original.Select((s,i)=>i==0?s.Replace("Owner","Person"):s)),
                    "missing" => text.SequenceEqual(original.Select(s=>string.Join(';',s.Split(';').Where((_,i)=>i!=1)))),
                    _ => text.Length==7 && text[0].Split(';').Count(s=>s=="Due")==2
                };
                Check(name+" / полный тестовый файл",sameInput);
                ((CheckBox)window.FindName("ByName")).IsChecked=false;
                Run("LoadCsv",PathOf(name));
                Run("SaveCsv",temp);
                Check(name+" / строгий режим",CsvStore.Read(temp).Rows.SequenceEqual(rows) &&
                    grid.Items.Cast<Ticket>().SequenceEqual(rows));
            }
            Run("LoadCsv",PathOf("partial"));
            Check("После ошибки в строке 2 прочитаны обе следующие строки",grid.Items.Cast<Ticket>()
                .SequenceEqual(result.Rows) && ((TextBlock)window.FindName("StatusText")).Text.Contains("Строка 2."));
            var picker=(DatePicker)window.FindName("ControlDate");
            foreach(int offset in new[]{0,1})
            {
                picker.SelectedDate=DateTime.MinValue.AddDays(offset);
                Run("LoadTestData");
                Check("Нижняя граница контрольной даты "+(offset+1),grid.Items.Cast<Ticket>()
                    .SequenceEqual(result.Rows) && ((TextBlock)window.FindName("StatusText")).Text.Contains("03.01.0001"));
            }
            foreach(var date in new[]{day,new DateTime(2026,11,4)})
            {
                picker.SelectedDate=date;
                Run("LoadTestData");
                Run("CountOverdue_Click",window,new System.Windows.RoutedEventArgs());
                bool counted=((TextBlock)window.FindName("StatusText")).Text.Contains("журнале: 1.");
                Run("Operator_Click",window,new System.Windows.RoutedEventArgs());
                bool filter=grid.Items.Count==1 && ((Ticket)grid.Items[0]).Id==101;
                Run("All_Click",window,new System.Windows.RoutedEventArgs());
                Check($"Встроенные записи и сброс фильтра на {date:dd.MM.yyyy}",
                    counted && filter && grid.Items.Count==2);
            }
            Check("Неизменные заказы на 04.11.2026", CsvStore.CountOverdue(rows,new DateTime(2026,11,4))==5);
            // Получаем все 5! перестановок без подстановки ожидаемых Id в основной код.
            static IEnumerable<int[]> Permute(int[] cols)
            {
                if(cols.Length==0){yield return [];yield break;}
                foreach(int i in cols)
                    foreach(var rest in Permute(cols.Where(x=>x!=i).ToArray()))
                        yield return [i,..rest];
            }
            int total=0, strict=0;
            var input=File.ReadAllLines(PathOf("variant-check-13")).Select(l=>l.Split(';')).ToArray();
            foreach(var order in Permute([0,1,2,3,4]))
            {
                File.WriteAllLines(temp,input.Select(row=>string.Join(';',order.Select(i=>row[i]))));
                var mapped=CsvStore.Read(temp,true);
                if(mapped.Warnings.Count==0 && mapped.Rows.SequenceEqual(rows)) total++;
                try
                {
                    var r=CsvStore.Read(temp);
                    if(!order.SequenceEqual(new[]{0,1,2,3,4}) || !r.Rows.SequenceEqual(rows))
                        throw new Exception("Принята неверная последовательность полей");
                    strict++;
                }
                catch(InvalidDataException) {}
            }
            Check($"Перестановки. По именам {total}/120, строгий режим {strict}/120", total==120 && strict==1);
            Console.WriteLine($"Пройдено {n} проверок.");
        }
        finally { File.Delete(temp); }
    }
}
