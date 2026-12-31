using Microsoft.Win32;

namespace Ripple;

public partial class Shell
{
    async void ExportBackup()
    {
        var pick = new SaveFileDialog { Filter = "Ripple 完整备份|*.ripple.zip", FileName = "Ripple-backup.ripple.zip", DefaultExt = ".ripple.zip" };
        if (pick.ShowDialog(this) != true) return;
        try
        {
            var snapshot = lib.Snapshot();
            Info("正在制作完整备份");
            await Task.Run(() => LibraryBackup.Create(snapshot, pick.FileName));
            Info("完整备份已保存");
        }
        catch (Exception e) { Info("备份失败 · " + e.Message); }
    }

    void ImportBackup()
    {
        var pick = new OpenFileDialog { Filter = "Ripple 完整备份|*.ripple.zip" };
        if (pick.ShowDialog(this) != true) return;
        var prompt = Txt("恢复会用备份中的设置和音效库替换当前列表；当前音频文件仍保留在本机。正在播放或录制的内容会停止。", 14, Ink);
        prompt.TextWrapping = TextWrapping.Wrap;
        ShowPanel("确认恢复备份", Col(prompt, Row(Pill("取消", Dismiss), Pill("恢复", async () =>
        {
            Dismiss();
            StopAll();
            EndRecord(true);
            try
            {
                saveTimer.Stop();
                await storage.Queue(lib, ex => Debug.WriteLine(ex));
                var restored = await Task.Run(() => LibraryBackup.Restore(pick.FileName, dataRoot));
                lib = restored;
                audio.Lib = restored;
                last = lib.Clips.FirstOrDefault();
                editing = null;
                RegisterKeys();
                Go(Screen.Dashboard);
                SaveNow();
                Info("备份已恢复；未找到的输出设备可在偏好设置重选");
            }
            catch (Exception e) { Info("恢复失败 · " + e.Message); }
        }, true).M(8)).Align(HorizontalAlignment.Right).M(0, 20)));
    }

    void ExportDiagnostic()
    {
        var pick = new SaveFileDialog { Filter = "JSON 诊断摘要|*.json", FileName = "Ripple-diagnostic.json" };
        if (pick.ShowDialog(this) != true) return;
        try
        {
            File.WriteAllText(pick.FileName, DiagnosticReport.Create(lib, audio));
            Info("脱敏诊断摘要已保存");
        }
        catch (Exception e) { Info("诊断导出失败 · " + e.Message); }
    }
}
