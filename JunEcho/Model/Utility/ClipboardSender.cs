using System;
using System.IO;
using System.Threading.Tasks;

using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

using Win32Library.Common.Core;
using Win32Library.Window;

namespace JunEcho.Model.Utility
{
    /// <summary>
    /// 剪贴板发送工具：复制文件到剪贴板并模拟粘贴，完成后自动恢复原始剪贴板内容
    /// </summary>
    public static class ClipboardSender
    {
        /// <summary>
        /// 发送文件到剪贴板并模拟粘贴
        /// </summary>
        /// <param name="filePath">要发送的文件路径</param>
        /// <param name="targetHwnd">目标窗口句柄，用于模拟粘贴</param>
        /// <param name="restoreDelay">恢复剪贴板前的延迟（毫秒）</param>
        /// <returns>是否成功</returns>
        public static async Task<bool> SendFileAsync(string filePath, IntPtr targetHwnd = default, int restoreDelay = 100)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return false;

            // 备份原始剪贴板内容
            var backupContent = Clipboard.GetContent();
            var backupText = backupContent.Contains(StandardDataFormats.Text)
                ? await backupContent.GetTextAsync()
                : null;

            try
            {
                // 获取文件
                var file = await StorageFile.GetFileFromPathAsync(filePath);

                // 设置文件到剪贴板
                var dataPackage = new DataPackage();
                dataPackage.SetStorageItems([file]);
                Clipboard.SetContent(dataPackage);

                // 如果指定了目标窗口，模拟Ctrl+V粘贴
                if (targetHwnd != IntPtr.Zero)
                {
                    WindowHelper.SendKey(targetHwnd, VK.V, ModifierKey.Ctrl);
                    WindowHelper.SendKey(targetHwnd, VK.RETURN, ModifierKey.None);
                }

                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                // 延迟后恢复原始剪贴板
                await Task.Delay(restoreDelay);
                Clipboard.Clear();
                if (backupText != null)
                {
                    var restorePackage = new DataPackage();
                    restorePackage.SetText(backupText);
                    Clipboard.SetContent(restorePackage);
                }
            }
        }

        /// <summary>
        /// 仅复制文件到剪贴板（不模拟粘贴，不恢复）
        /// </summary>
        /// <param name="filePath">要复制的文件路径</param>
        /// <returns>是否成功</returns>
        public static async Task<bool> CopyFileToClipboardAsync(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return false;

            try
            {
                var file = await StorageFile.GetFileFromPathAsync(filePath);
                var dataPackage = new DataPackage();
                dataPackage.SetStorageItems([file]);
                Clipboard.SetContent(dataPackage);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
