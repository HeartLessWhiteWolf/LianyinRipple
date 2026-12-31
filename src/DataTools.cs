using Microsoft.Win32;

namespace Ripple;

public partial class Shell
{
    bool dataBusy, saveDeferred;

    UIElement DataSection() => Section("数据与诊断",
        SelectRow("完整备份", "含音频、垃圾箱、封面和个人设置。备份未加密，请妥善保管。",
            Row(Pill("导出备份", ExportBackup), Pill("从备份恢复", ImportBackup).M(8))),
        SelectRow("诊断摘要", "仅含版本、数量、运行状态和内存用量。可先预览再保存。",
            Pill("预览摘要", PreviewDiagnostic)));

    async Task RunDataJob(string progress, Func<Task<string>> work)
    {
        if (dataBusy || importing)
        {
            Info("请等待当前导入或备份完成");
            return;
        }
        dataBusy = true;
        IsEnabled = false;
        Info(progress);
        try { Info(await work()); }
        catch (Exception ex)
        {
            string reason = ex switch
            {
                InvalidDataException => ex.Message,
                FileNotFoundException => "音频、封面或备份文件缺失",
                UnauthorizedAccessException => "请检查目录的读写权限",
                IOException => "请检查磁盘空间、文件占用和读写权限",
                _ => "请检查备份格式和设备状态"
            };
            Info("操作未完成 · " + reason);
        }
        finally
        {
            dataBusy = false;
            IsEnabled = true;
            if (saveDeferred)
            {
                saveDeferred = false;
                Save();
            }
        }
    }

    async void ExportBackup()
    {
        var pick = new SaveFileDialog { Filter = "Ripple 完整备份|*.ripple.zip",
            FileName = $"Ripple-{DateTime.Today:yyyyMMdd}.ripple.zip", DefaultExt = ".ripple.zip" };
        if (pick.ShowDialog(this) != true) return;
        string path = pick.FileName;
        await RunDataJob("正在检查并打包音频和封面…", async () =>
        {
            var snapshot = lib.Snapshot();
            await Task.Run(() => LibraryBackup.Create(snapshot, path, dataRoot));
            return $"备份已保存 · {snapshot.Clips.Count} 条音效，垃圾箱 {snapshot.Trash.Count} 条";
        });
    }

    void ImportBackup()
    {
        var pick = new OpenFileDialog { Filter = "Ripple 完整备份|*.ripple.zip;*.zip" };
        if (pick.ShowDialog(this) != true) return;
        var prompt = Txt("将停止播放、共享、语音监听、耳返、变声和录音。校验通过后，备份会替换当前列表、规则和设置。原有音频留在本机，不会自动合并。", 14, Ink);
        prompt.TextWrapping = TextWrapping.Wrap;
        ShowPanel("恢复并替换当前音效库", Col(prompt,
            Row(Pill("取消", Dismiss), Pill("确认恢复", () => _ = RestoreBackupAsync(pick.FileName), true).M(8))
                .Align(HorizontalAlignment.Right).M(0, 20)));
    }

    async Task RestoreBackupAsync(string path)
    {
        Dismiss();
        await RunDataJob("正在校验备份，完成前请勿退出…", async () =>
        {
            mini?.Close();
            StopAll();
            EndCapture();
            saveDeferred |= saveTimer.IsEnabled;
            saveTimer.Stop();
            // Drain any outstanding write before committing the replacement index.
            await storage.WhenIdle();
            var pending = saveDeferred ? lib.Snapshot() : null;
            var result = await Task.Run(() =>
            {
                var ids = Devices.All(DataFlow.Render).Select(d => d.Id).ToArray();
                return LibraryBackup.Restore(path, dataRoot, ids, pending);
            });
            saveDeferred = false;
            lib = result.Data;
            audio.Lib = lib;
            compact = lib.ListMode;
            drafts.Clear();
            history.Clear();
            latestHit = "还没有命中口令";
            dryRun = false;
            filter = "全部音效";
            query = "";
            groupFilter = null;
            pageIndex = 0;
            last = lib.Clips.FirstOrDefault();
            editing = null;
            RegisterKeys();
            page = Screen.Dashboard;
            Restyle();
            saveTimer.Stop(); // Already committed. Do not immediately replace the pre-restore .bak.
            UpdatePlayer();
            ShowRestoreWarnings(result);
            return $"已恢复 {lib.Clips.Count} 条音效 · {lib.Rules.Count} 条口令";
        });
    }

    void ShowRestoreWarnings(LibraryBackup.Result result)
    {
        if (result.OutputMissing || result.UnlinkedRules > 0)
        {
            var warnings = new StackPanel();
            if (result.OutputMissing)
                warnings.Add(Txt("原监听设备不可用，已改用系统默认输出。请在偏好设置重新选择。", 13, Ink));
            if (result.UnlinkedRules > 0)
                warnings.Add(Txt($"旧包中有 {result.UnlinkedRules} 条播放口令无法匹配，已停用。请重新关联音效。", 13, Ink));
            warnings.Add(Row(Pill("完成", Dismiss), Pill("偏好设置", () => { Dismiss(); Go(Screen.Settings); }).M(8),
                Pill("管理口令", () => { Dismiss(); Go(Screen.Speech); }).M(8)).M(0, 16));
            ShowPanel("已恢复，请检查设置", warnings, 540);
        }
    }

    void PreviewDiagnostic()
    {
        string report = DiagnosticReport.Create(lib, audio, new(Devices.Installed != "", speech != null,
            ear != null, recording != null, bindings.Keys.Count(k => k >= 100)));
        void Export()
        {
            var pick = new SaveFileDialog { Filter = "JSON 诊断摘要|*.json", FileName = "Ripple-diagnostic.json" };
            if (pick.ShowDialog(this) != true) return;
            try
            {
                LibraryBackup.WriteExport(pick.FileName, dataRoot, s => s.Write(System.Text.Encoding.UTF8.GetBytes(report)));
                Dismiss();
                Info("已保存预览中的诊断摘要");
            }
            catch (Exception) { Info("无法写入，请在 Ripple 数据目录以外选择可写位置"); }
        }
        var preview = new TextBox { Text = report, IsReadOnly = true, Height = 290,
            FontFamily = new FontFamily("Consolas"), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        ShowPanel("诊断摘要", Col(Txt("以下是将保存的完整内容，仅保存到本机。", 13, Sub),
            preview.M(0, 12), Row(Pill("取消", Dismiss), Pill("保存 JSON", Export, true).M(8))
                .Align(HorizontalAlignment.Right).M(0, 14)));
    }
}
