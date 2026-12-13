using System.Runtime.InteropServices;

sealed partial class MainForm
{
    readonly Button cleanup=new(){Text="Очистить копии…",Enabled=false};
    List<(string[] Files,string Digest)> copies=new();
    void resetCleanup(){cleanup.Enabled=false; copies=new();}

    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct ShellOperation
    {
        public IntPtr owner;
        public uint operation;
        public string source;
        public IntPtr destination;
        public ushort flags;
        public int aborted;
        public IntPtr mappings,title;
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,EntryPoint="SHFileOperationW",ExactSpelling=true)]
    static extern int SHFileOperation(ref ShellOperation op);

    static void SendToBin(string file,IntPtr owner)
    {
        if(file.Length>=260 || new DriveInfo(Path.GetPathRoot(file)!).DriveType!=DriveType.Fixed)
            throw new IOException(Ui.T("Требуется локальный диск и путь короче 260 символов."));
        // FOF_ALLOWUNDO, FOF_WANTNUKEWARNING, FOF_NOCONFIRMATION, FOF_SILENT
        var op=new ShellOperation{owner=owner,operation=3,source=file+"\0\0",flags=0x4054};
        int code=SHFileOperation(ref op);
        if(op.aborted!=0) throw new OperationCanceledException();
        if(code!=0 || File.Exists(file)) throw new IOException((Ui.English ? $"Windows Recycle Bin error ({code})" : $"Ошибка Корзины Windows ({code})"));
    }

    void ReviewCopies()
    {
        if(active!=null || copies.Count==0) return;
        string root=folder.Text.Trim();
        using var dialog=new Form{Text=Ui.T("PinShelf   /   Проверка копий"),StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(850,550),MinimumSize=new Size(670,400),Font=Font,BackColor=Color.White};
        var list=new ListView{View=View.Details,FullRowSelect=true,CheckBoxes=true,Dock=DockStyle.Fill,
            ShowItemToolTips=true,HeaderStyle=ColumnHeaderStyle.Nonclickable};
        list.Columns.Add(Ui.T("Группа"),88);
        list.Columns.Add(Ui.T("Действие"),140);
        list.Columns.Add(Ui.T("Файл"),412);
        list.Columns.Add(Ui.T("Изменён"),166);
        var top=new Label{Dock=DockStyle.Top,Height=70,Padding=new Padding(12),BackColor=Color.FromArgb(29,43,65),
            ForeColor=Color.White,Text=Ui.T("Отмеченные файлы отправятся в Корзину. Оставьте хотя бы один файл в каждой группе.\nПо умолчанию остаётся файл с самой ранней датой изменения.")};
        var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=60,Padding=new Padding(8),WrapContents=false};
        var apply=new Button{Width=215,Height=36,Text=Ui.T("В Корзину"),BackColor=Color.FromArgb(179,18,53),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
        var none=new Button{Text=Ui.T("Снять отметки"),Width=145,Height=36};
        var defaults=new Button{Text=Ui.T("Оставить старые"),Width=160,Height=36};
        var close=new Button{Text=Ui.T("Отмена"),Width=100,Height=36,DialogResult=DialogResult.Cancel};
        bar.Controls.AddRange(new Control[]{apply,none,defaults,close});
        using var tips=new ToolTip();
        SetTips(tips,
            (apply,"Проверить и переместить отмеченные копии в Корзину.","Verify and recycle the selected copies."),
            (none,"Снять отметки со всех копий.","Uncheck all copies."),
            (defaults,"Отметить все копии, кроме самой старой в каждой группе.","Check all but the oldest file in each group."),
            (close,"Закрыть окно и сохранить все копии.","Close and keep all copies."));
        dialog.Controls.AddRange(new Control[]{list,top,bar});
        dialog.CancelButton=close;
        var rows=new List<ListViewItem[]>();
        int selected=0;
        void PaintRow(ListViewItem item,bool check)
        {
            item.SubItems[1].Text=check?Ui.T("В Корзину"):Ui.T("Оставить");
            item.ForeColor=check?Color.Firebrick:Color.SeaGreen;
        }
        foreach(var group in copies)
        {
            var items=group.Files.Select((file,i)=>{
                var item=new ListViewItem(new[]{(rows.Count+1).ToString(),"",Path.GetRelativePath(root,file),
                    File.GetLastWriteTime(file).ToString("dd.MM.yyyy HH:mm")}){Tag=file,ToolTipText=file,Checked=i!=0};
                PaintRow(item,i!=0);
                return item;
            }).ToArray();
            selected+=items.Length-1;
            rows.Add(items);
            list.Items.AddRange(items);
        }
        void UpdateCount(){apply.Text=(Ui.English ? $"Recycle ({selected})" : $"В Корзину ({selected})");apply.Enabled=selected>0;}
        UpdateCount();
        list.ItemCheck+=(_,e)=>{
            var item=list.Items[e.Index];
            bool check=e.NewValue==CheckState.Checked;
            if(check && rows[int.Parse(item.Text)-1].All(x=>x==item || x.Checked)){
                e.NewValue=e.CurrentValue;
                top.Text=Ui.T("В группе должен остаться один файл. Сначала снимите отметку с другого файла.");
                return;
            }
            if(e.CurrentValue==e.NewValue) return;
            selected+=check?1:-1;
            PaintRow(item,check);
            UpdateCount();
        };
        none.Click+=(_,_)=>{foreach(var group in rows) foreach(var row in group)row.Checked=false;};
        defaults.Click+=(_,_)=>{foreach(var group in rows){group[0].Checked=false;foreach(var row in group.Skip(1))row.Checked=true;}};
        bool busy=false;
        dialog.FormClosing+=(_,e)=>{if(busy)e.Cancel=true;};
        apply.Click+=async (_,_)=>{
            if(busy || selected==0 || rows.Any(group=>group.All(x=>x.Checked))) return;
            if(MessageBox.Show(dialog,(Ui.English ? $"Move {selected} checked files to the Recycle Bin?\n\nIf Windows offers to delete them permanently, choose No." : $"Переместить отмеченные файлы в Корзину? Количество — {selected}.\n\nЕсли Windows предложит безвозвратное удаление, выберите «Нет»."),
                Ui.T("Подтверждение"),MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            busy=true;
            list.Enabled=bar.Enabled=false;
            int moved=0,skipped=0;
            try {
                for(int i=0;i<rows.Count;i++)
                {
                    var keeper=(string)rows[i].First(x=>!x.Checked).Tag!;
                    foreach(var item in rows[i].Where(x=>x.Checked))
                    {
                        string file=(string)item.Tag!;
                        top.Text=(Ui.English ? $"Checking {moved+skipped+1} of {selected} • {item.SubItems[2].Text}" : $"Проверяю {moved+skipped+1} из {selected} • {item.SubItems[2].Text}");
                        try {
                            var ok=await Task.Run(()=>CopyCheck.Recycle(keeper,file,copies[i].Digest,
                                p=>dialog.Invoke((Action)(()=>SendToBin(p,dialog.Handle)))));
                            if(ok){moved++;Journal("В Корзине",item.SubItems[2].Text);}
                            else {skipped++;Journal("Пропуск",Ui.T("Файл изменился • ")+file);}
                        } catch(Exception ex) when(ex.GetBaseException() is OperationCanceledException){throw new OperationCanceledException();}
                          catch(Exception ex){skipped++;Journal("Ошибка",file+" • "+ex.GetBaseException().Message);}
                    }
                }
            } catch(OperationCanceledException){Journal("Остановлено",Ui.T("Очистка отменена"));}
            finally {
                status.Text=stats.Text=(Ui.English ? $"Recycled {moved}   •   Skipped {skipped}   •   Remaining {selected-moved-skipped}" : $"В Корзине {moved}   •   Пропущено {skipped}   •   Осталось без обработки {selected-moved-skipped}");
                Journal("Готово",status.Text);
                resetCleanup();
                busy=false;
                dialog.Close();
            }
        };
        dialog.ShowDialog(this);
    }
}

sealed partial class MainForm
{
    readonly HashSet<string> reviewedFolders=new(StringComparer.OrdinalIgnoreCase);
    void ReviewLegacy(string root)
    {
        if(IsDisposed || closing || active!=null || loadFailed || root!=loadedFolder ||
            !Directory.Exists(root) || reviewedFolders.Contains(root)) return;
        try {
            bool legacy=Catalog.HasLegacy(root);
            if(!legacy && !File.Exists(Path.Combine(root,"checksums.txt"))) return;
            if(!legacy && !File.Exists(Path.Combine(root,"pinshelf.db"))) return;
            string[] names;
            using(var guard=Checksums.Lock(root))
            using(var db=new Catalog(root)){
                if(legacy) db.Import(root);
                names=db.RedundantFiles(root);
            }
            if(names.Length==0) return;
            reviewedFolders.Add(root);
            using var dialog=new Form{Text=Ui.T("PinShelf — старые служебные файлы"),Font=Font,ClientSize=new Size(680,410),
                StartPosition=FormStartPosition.CenterParent,MinimizeBox=false,MinimumSize=new Size(600,340)};
            var note=new Label{Dock=DockStyle.Top,Height=88,Padding=new Padding(10),AutoEllipsis=true,
                Text=Ui.T("Данные этих файлов уже есть в базе. Переместить отмеченные файлы в Корзину?\r\n")+root};
            var list=new CheckedListBox{Dock=DockStyle.Fill,CheckOnClick=true,HorizontalScrollbar=true};
            foreach(var name in names) list.Items.Add(name,true);
            var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=58,Padding=new Padding(8),FlowDirection=FlowDirection.RightToLeft};
            var keep=new Button{Text=Ui.T("Оставить всё"),Width=160,Height=34,DialogResult=DialogResult.Cancel};
            var remove=new Button{Text=Ui.T("В Корзину"),Width=160,Height=34,DialogResult=DialogResult.OK};
            bar.Controls.AddRange(new Control[]{keep,remove});
            using var tips=new ToolTip();
            SetTips(tips,
                (list,"Отметьте старые файлы для переноса в Корзину.","Check old files to recycle."),
                (keep,"Оставить все старые файлы в папке.","Keep all old files in the folder."),
                (remove,"Повторно проверить и переместить отмеченные файлы в Корзину.","Recheck and recycle selected files."));
            dialog.Controls.AddRange(new Control[]{list,note,bar});
            dialog.AcceptButton=dialog.CancelButton=keep;
            dialog.ActiveControl=keep;
            if(dialog.ShowDialog(this)!=DialogResult.OK || list.CheckedItems.Count==0) return;
            int moved=0;
            using var locked=Checksums.Lock(root);
            using var check=new Catalog(root,readOnly:true);
            foreach(string name in list.CheckedItems){
                if(!check.Redundant(root,name)) continue;
                SendToBin(Path.Combine(root,name),Handle);
                moved++;
            }
            status.Text=(Ui.English ? $"Moved {moved} of {list.CheckedItems.Count} files to the Recycle Bin. Changed files were kept." : $"В Корзину перемещено {moved} из {list.CheckedItems.Count}. Изменённые файлы оставлены.");
        } catch(OperationCanceledException){status.Text=Ui.T("Очистка отменена.");}
        catch(Exception e){status.Text=Ui.T("Проверка старых файлов. ")+e.Message;}
    }
}
