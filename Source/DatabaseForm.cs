using System.Data;

sealed partial class MainForm
{
    Control SetupDatabase()
    {
        var path=new TextBox{ReadOnly=true};
        var browse=new Button();
        var reload=new Button();
        var table=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
        var search=new TextBox();
        var count=Caption("");
        var copy=new Button{Enabled=false};
        var export=new Button{Enabled=false};
        var detail=new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,MaxLength=0};
        var grid=new DataGridView{
            ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,
            AllowUserToResizeRows=false,RowHeadersVisible=false,MultiSelect=false,
            SelectionMode=DataGridViewSelectionMode.CellSelect,BackgroundColor=SystemColors.Window,
            AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,BorderStyle=BorderStyle.FixedSingle
        };
        var databasePath=Line((path,0),(browse,138),(reload,124));
        database.Controls.Add(Rows(
            (Line((table,334),(search,0)),42),
            (count,32),(grid,0),
            (Line((copy,225),(new Panel(),0),(export,165)),44),
            (Line((detail,0)),146)));
        string root="";
        int revision=0;
        DataTable? snapshot=null;
        string Raw()=>grid.CurrentCell?.Value?.ToString()??"";
        void Preview(){
            string value=Raw();
            copy.Enabled=value.Length>0;
            detail.Text=TableSnapshot.Pretty(value).ReplaceLineEndings();
        }
        grid.CurrentCellChanged+=(_,_)=>Preview();
        grid.DataBindingComplete+=(_,_)=>{
            bool sources=snapshot?.TableName=="sources";
            grid.AutoSizeRowsMode=sources?DataGridViewAutoSizeRowsMode.DisplayedCells:DataGridViewAutoSizeRowsMode.None;
            foreach(DataGridViewColumn column in grid.Columns){
                column.MinimumWidth=90;
                column.SortMode=DataGridViewColumnSortMode.Automatic;
                if(sources){
                    column.Visible=column.DataPropertyName!="key";
                    if(column.DataPropertyName=="url"){
                        column.FillWeight=240;
                        column.DefaultCellStyle.WrapMode=DataGridViewTriState.True;
                    }
                    if(column.DataPropertyName=="url_origin"){
                        column.HeaderText=Ui.English?"URL source":"Источник URL";
                        column.FillWeight=65;
                    }
                }
            }
            Preview();
        };
        void Filter(){
            if(snapshot==null)return;
            var view=TableSnapshot.Filter(snapshot,search.Text.Trim());
            if(grid.DataSource is DataView old && old.Table==snapshot)view.Sort=old.Sort;
            grid.DataSource=view;
            count.Text=Ui.English?$"Read only   •   Rows {view.Count} of {snapshot.Rows.Count}":
                $"Только чтение   •   Строк {view.Count} из {snapshot.Rows.Count}";
            if(snapshot.TableName=="sources")
                count.Text+=Ui.English?"   •   events = logged, originals = inferred":"   •   events — из журнала, originals — восстановлено";
            export.Enabled=view.Count>0;
            Preview();
        }
        var debounce=new System.Windows.Forms.Timer{Interval=250};
        Disposed+=(_,_)=>{revision++;debounce.Dispose();};
        debounce.Tick+=(_,_)=>{debounce.Stop();Filter();};
        search.TextChanged+=(_,_)=>{debounce.Stop();export.Enabled=false;debounce.Start();};
        async void LoadTable(){
            if(table.SelectedIndex<0)return;
            int request=++revision;
            string name=TableSnapshot.Names[table.SelectedIndex],dir=root;
            snapshot=null;
            grid.DataSource=null;
            detail.Clear();
            copy.Enabled=export.Enabled=false;
            path.Text=Path.Combine(dir,"pinshelf.db");
            if(!Path.IsPathFullyQualified(dir) || !File.Exists(path.Text)){
                count.Text=Ui.English?"No pinshelf.db in this folder.":"В этой папке нет pinshelf.db.";
                return;
            }
            count.Text=Ui.English?"Reading…":"Чтение…";
            try {
                var data=await Task.Run(()=>TableSnapshot.Read(dir,name));
                if(IsDisposed || revision!=request)return;
                if(data.Columns.Count==0){
                    count.Text=Ui.English?"Table unavailable in this database.":"В этой базе нет такой таблицы.";
                    return;
                }
                snapshot=data;
                Filter();
            } catch(Exception e){if(!IsDisposed && revision==request)count.Text=e.Message;}
        }
        refreshDatabase=()=>{root=last??folder.Text.Trim();LoadTable();};
        table.SelectionChangeCommitted+=(_,_)=>{search.Clear();LoadTable();};
        browse.Click+=(_,_)=>{
            using var dialog=new FolderBrowserDialog{InitialDirectory=FolderPreference.StartAt(root)};
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            root=dialog.SelectedPath;
            LoadTable();
        };
        reload.Click+=(_,_)=>LoadTable();
        copy.Click+=(_,_)=>{
            try {if(Raw()!="") Clipboard.SetText(Raw());}
            catch(Exception e){MessageBox.Show(this,e.Message,"PinShelf");}
        };
        export.Click+=(_,_)=>{
            if(grid.DataSource is not DataView rows)return;
            using var dialog=new SaveFileDialog{FileName=rows.Table!.TableName+".csv",Filter="CSV|*.csv",DefaultExt="csv"};
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            try {
                if(File.Exists(dialog.FileName)){
                    MessageBox.Show(this,Ui.English?"Choose a new file name.":"Выберите новое имя файла.");return;
                }
                TableSnapshot.Export(rows,dialog.FileName);
            } catch(Exception e){MessageBox.Show(this,e.Message,"PinShelf");}
        };
        translations.Add(()=>{
            int index=Math.Max(table.SelectedIndex,0);
            string[] labels=Ui.English?["Files and hashes","Image sources","Downloads","Events","Renames","Imports","Folder settings"]:
                ["Файлы и контрольные суммы","Источники","Задания","События","Переименования","Импорт","Настройки папки"];
            table.Items.Clear();
            for(int i=0;i<labels.Length;i++)table.Items.Add(TableSnapshot.Names[i]+" — "+labels[i]);
            table.SelectedIndex=index;
            browse.Text=Ui.T("Выбрать…");
            reload.Text=Ui.T("Обновить");
            search.PlaceholderText=Ui.English?"Search all columns":"Поиск по всем столбцам";
            copy.Text=Ui.English?"Copy value":"Копировать значение";
            export.Text=Ui.English?"Export CSV…":"Экспорт CSV…";
            SetTips(tips,
                (path,"Путь к базе, открытой только для чтения.","Database opened read-only."),
                (browse,"Посмотреть базу другой папки без смены настроек загрузки.","Inspect another folder without changing download settings."),
                (reload,"Заново прочитать таблицу с диска.","Read this table from disk again."),
                (table,"Выберите таблицу базы PinShelf.","Choose a PinShelf table."),
                (search,"Оставить строки, содержащие этот текст.","Show rows containing this text."),
                (copy,"Скопировать исходное значение ячейки.","Copy the original cell value."),
                (export,"Сохранить отфильтрованные строки в новый CSV.","Save filtered rows to a new CSV file."),
                (detail,"Полное значение ячейки. JSON показан с отступами.","Full cell value with formatted JSON."));
            if(tabs.SelectedTab==database)LoadTable();
        });
        return databasePath;
    }
}
