using Microsoft.Win32;               // Windows对话框（打开文件、保存文件）
using Newtonsoft.Json;                // JSON序列化
using Newtonsoft.Json.Linq;           // JSON对象操作
using System;                        // 系统基础类型
using System.Collections.Generic;    // 集合类型
using System.Collections.ObjectModel; // 可观察集合（用于UI绑定）
using System.IO;                     // 文件操作
using System.Net;                    // 网络基础
using System.Net.Http;              // HTTP客户端
using System.Security.Cryptography; // 加密算法（MD5）
using System.Threading.Tasks;       // 异步编程
using System.Windows;               // WPF基础
using System.Windows.Controls;     // WPF控件
using System.Windows.Input;        // 鼠标/键盘事件

namespace BaiduPanClient
{
    // 主窗口类，WPF应用程序的主界面
    public partial class MainWindow : Window
    {
        // 百度网盘访问令牌（用户身份凭证）
        private string accessToken = "";

        // 当前浏览的目录路径（百度网盘要求以/apps/开头）
        private string currentDir = "/apps/调用类型/";

        // 文件列表的数据源（用于UI绑定）
        ObservableCollection<FileItem> files = new ObservableCollection<FileItem>();

        // ===== 构造函数 =====
        public MainWindow()
        {
            InitializeComponent();
            FileList.ItemsSource = files;  // 设置列表控件的数据源
            Loaded += async (_, _) => await ConnectFromSettingsAsync();
        }

        // 启动时按 clientsettings.json 连接服务端并加载目录。
        private async Task ConnectFromSettingsAsync()
        {
            try
            {
                accessToken = await new AuthService().GetAccessTokenAsync();
                if (string.IsNullOrWhiteSpace(accessToken))
                {
                    MessageBox.Show("未获取到 token");
                    return;
                }

                LoadFiles();
            }
            catch (Exception ex)
            {
                MessageBox.Show("连接服务端失败：" + ex.Message);
            }
        }

        // 复用HttpClient实例（避免端口耗尽并提升性能）
        private readonly HttpClient client = new HttpClient(new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.All,  // 自动解压（gzip/deflate）
            AllowAutoRedirect = true                           // 自动跟随重定向
        })
        {
            Timeout = TimeSpan.FromMinutes(30)  // 设置30分钟超时
        };

        // ===== 刷新按钮点击事件 =====
        // 重新加载当前目录的文件列表
        private void Refresh_Click(object sender, RoutedEventArgs e)
        {
            // 检查是否已登录
            if (string.IsNullOrEmpty(accessToken))
            {
                MessageBox.Show("尚未连接到服务端");
                return;
            }

            // 从UI输入框同步目录
            ReadInputsIfExists();
            LoadFiles();
        }

        // ===== 下载按钮点击事件 =====
        // 下载选中的文件到本地
        private void Download_Click(object sender, RoutedEventArgs e)
        {
            // 检查是否已登录
            if (string.IsNullOrEmpty(accessToken))
            {
                MessageBox.Show("尚未连接到服务端");
                return;
            }

            // 获取当前选中的文件项
            var item = FileList.SelectedItem as FileItem;
            if (item == null)
            {
                MessageBox.Show("请选择文件");
                return;
            }

            // 执行下载
            DownloadFile(item);
        }

        // ===== 文件列表双击事件 =====
        // 双击文件夹进入该目录
        private void FileList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            // 判断选中项是否为文件夹
            if (FileList.SelectedItem is FileItem item && item.IsFolder)
            {
                // 更新当前目录为选中文件夹的路径
                currentDir = item.Path;

                // 同步更新UI中的路径输入框
                if (DirBox != null)
                    DirBox.Text = currentDir;

                // 加载新目录的文件列表
                LoadFiles();
            }
        }

        // ===== 目录输入框文本改变事件 =====
        // 手动同步currentDir变量
        private void DirBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (DirBox != null)
                currentDir = DirBox.Text.Trim();
        }
        
        // ===== 窗口拖拽放下事件 =====
        // 将文件拖拽到窗口时触发上传
        private void Window_Drop(object sender, DragEventArgs e)
        {
            // 同步UI参数
            ReadInputsIfExists();

            // 检查拖拽的数据是否为文件列表
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] localFiles = (string[])e.Data.GetData(DataFormats.FileDrop);

                // 遍历所有拖拽的文件，启动异步上传（不阻塞UI）
                foreach (var f in localFiles)
                {
                    _ = UploadFileAsync(f);
                }
            }
        }

        // 同步UI输入参数
        // 从界面的DirBox读取目录路径（浏览和上传共用同一个输入框）
        private void ReadInputsIfExists()
        {
            try
            {
                // 查找DirBox控件，获取统一的目录路径
                var dirBox = FindName("DirBox") as System.Windows.Controls.TextBox;

                if (dirBox != null && !string.IsNullOrWhiteSpace(dirBox.Text))
                    currentDir = dirBox.Text.Trim();
            }
            catch
            {
                // 忽略所有异常（控件不存在等情况）
            }
        }

        /// <summary>
        /// 将字节数格式化为人类可读的大小字符串
        /// </summary>
        /// <param name="bytes">字节数</param>
        /// <returns>格式化后的大小字符串（如 "1.5 MB"）</returns>
        private string FormatSize(long bytes)
        {
            double b = bytes;
            string[] units = { "B", "KB", "MB", "GB", "TB" };  // 单位数组
            int i = 0;

            // 循环除以1024直到无法再分或达到最大单位
            while (b >= 1024 && i < units.Length - 1)
            {
                b /= 1024;
                i++;
            }

            // 格式化为最多两位小数
            return $"{b:0.##} {units[i]}";
        }

        // ===== 获取远程上传目录（从DirBox读取并规范化路径） =====
        private string GetRemoteUploadDir()
        {
            string dir = DirBox?.Text?.Trim() ?? "";
            dir = dir.Replace("\\", "/").TrimStart('/');  // 统一斜杠，去掉开头的/
            if (!dir.EndsWith("/"))
                dir += "/";
            return "/" + dir;  // 确保以/开头和结尾
        }

        // ===== 加载文件列表 =====
        // 从百度网盘API获取指定目录的文件列表
        private async void LoadFiles()
        {
            try
            {
                // 检查token是否有效
                if (string.IsNullOrWhiteSpace(accessToken))
                {
                    MessageBox.Show("尚未连接到服务端");
                    return;
                }
                accessToken = await new AuthService().GetAccessTokenAsync();
                // 从UI的DirBox获取当前目录
                string dirPath = DirBox?.Text?.Trim() ?? "";
                if (string.IsNullOrWhiteSpace(dirPath))
                {
                    MessageBox.Show("当前目录为空，请输入目录路径");
                    return;
                }

                // 清空现有列表
                files.Clear();

                // 构建文件列表API的URL
                string url =
                    "https://pan.baidu.com/rest/2.0/xpan/file?method=list"
                    + "&dir=" + Uri.EscapeDataString(dirPath)       // 当前目录
                    + "&access_token=" + Uri.EscapeDataString(accessToken)  // 访问令牌
                    + "&web=0&start=0&limit=200&order=name&desc=0";    // 分页和排序参数

                // 发送GET请求获取文件列表JSON
                string json = await client.GetStringAsync(url);
                JObject obj = JObject.Parse(json);

                // 检查错误码，0表示成功
                int errno = obj["errno"]?.ToObject<int>() ?? -1;
                if (errno != 0)
                {
                    // 根据错误码提供不同的错误提示
                    string hint = errno == 12
                        ? "\n\n提示：你的应用权限只能访问 /apps/xxx/ 目录。" +
                          "\n请确认：\n1) 你在开放平台创建的应用类别为\"网盘\"？" +
                          "\n2) 目录路径是否与应用的绑定目录一致？" +
                          "\n3) 尝试修改目录为 /apps/你的应用名/"
                        : "\n\n百度网盘接口返回错误，请确认应用权限是否包含该目录。";
                    MessageBox.Show("获取失败 errno=" + errno + "\n\n请求目录: " + dirPath + "\n" + json + hint);
                    return;
                }

                // 获取文件列表数组
                JArray? list = obj["list"] as JArray;
                if (list == null)
                {
                    MessageBox.Show("没有获取到文件列表，可能 Token 失效或目录无权限");
                    return;
                }

                // 遍历并添加每个文件项到列表
                foreach (var it in list)
                {
                    string name = it["server_filename"]?.ToString() ?? "";      // 文件名
                    long size = it["size"]?.ToObject<long>() ?? 0;               // 文件大小
                    int isDir = it["isdir"]?.ToObject<int>() ?? 0;               // 是否为目录
                    string path = it["path"]?.ToString() ?? "";                  // 文件路径
                    long fsid = it["fs_id"]?.ToObject<long>() ?? 0;              // 文件ID

                    // 创建FileItem并添加到ObservableCollection
                    files.Add(new FileItem
                    {
                        FsId = fsid,
                        IsDir = isDir,
                        Name = name,
                        Type = isDir == 1 ? "文件夹" : "文件",
                        Size = isDir == 1 ? "-" : FormatSize(size),
                        Path = path
                    });
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载失败：" + ex.Message);
            }
        }

        // ===== 下载文件 =====
        // 将指定文件下载到用户选择的位置
        private async void DownloadFile(FileItem item)
        {
            try
            {
                // 不支持下载文件夹（可扩展为递归下载/打包）
                if (item.IsFolder)
                {
                    MessageBox.Show("暂不支持下载文件夹（后续可做递归下载/打包）");
                    return;
                }

                // 显示保存文件对话框，让用户选择保存位置
                var sfd = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = item.Name,  // 默认文件名
                    Title = "保存到..."
                };
                if (sfd.ShowDialog() != true) return;  // 用户取消则返回

                accessToken = await new AuthService().GetAccessTokenAsync();
                // 步骤1：获取文件的下载链接（dlink）
                string metaUrl =
                    "https://pan.baidu.com/rest/2.0/xpan/multimedia?method=filemetas"
                    + "&access_token=" + Uri.EscapeDataString(accessToken)
                    + "&fsids=[" + item.FsId + "]&dlink=1";  // fsids必须是数组格式

                string metaJson = await client.GetStringAsync(metaUrl);
                JObject metaObj = JObject.Parse(metaJson);

                // 检查错误码
                int errno = metaObj["errno"]?.ToObject<int>() ?? 0;
                if (errno != 0)
                    throw new Exception("filemetas errno=" + errno + "\n" + metaJson);

                // 解析返回的下载链接列表
                var list = metaObj["list"] as JArray;
                if (list == null || list.Count == 0)
                    throw new Exception("获取下载链接失败：" + metaJson);

                string? dlink = list[0]?["dlink"]?.ToString();
                if (string.IsNullOrWhiteSpace(dlink))
                    throw new Exception("dlink为空：" + metaJson);

                // 步骤2：给下载链接拼接access_token（百度要求）
                string downloadUrl = dlink.Contains("?")
                    ? dlink + "&access_token=" + Uri.EscapeDataString(accessToken)
                    : dlink + "?access_token=" + Uri.EscapeDataString(accessToken);

                // 步骤3：流式下载文件（边下载边写入磁盘，节省内存）
                using var resp = await client.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead);
                if (!resp.IsSuccessStatusCode)
                {
                    string body = await resp.Content.ReadAsStringAsync();
                    throw new Exception($"下载失败 {(int)resp.StatusCode} {resp.ReasonPhrase}\n{body}");
                }

                // 获取响应流并写入文件
                await using var input = await resp.Content.ReadAsStreamAsync();
                await using var output = File.Create(sfd.FileName);

                // 128KB缓冲区，流式复制
                byte[] buffer = new byte[1024 * 128];
                while (true)
                {
                    int read = await input.ReadAsync(buffer, 0, buffer.Length);
                    if (read <= 0) break;  // 读取完毕
                    await output.WriteAsync(buffer, 0, read);
                }

                MessageBox.Show("下载完成：" + sfd.FileName);
            }
            catch (Exception ex)
            {
                MessageBox.Show("下载失败：" + ex.Message);
            }
        }

        // ===== 上传文件（内联实现） =====
        // 支持拖拽上传的文件处理
        private async Task UploadFileAsync(string localPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(accessToken))
                    throw new InvalidOperationException("尚未连接到服务端。");
                var uploader = new UploadFileAsync.BaiduPanUploadService();
                await uploader.UploadFileAsync(accessToken, localPath, GetRemoteUploadDir() + Path.GetFileName(localPath));
                MessageBox.Show("上传成功");
                LoadFiles();
            }
            catch (Exception ex) { MessageBox.Show("上传失败：" + ex.Message); }
        }
        // ===== 上传按钮点击事件 =====
        // 打开文件选择对话框上传单个文件
        private async void Upload_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // 检查是否已登录
                if (string.IsNullOrWhiteSpace(accessToken))
                {
                    MessageBox.Show("尚未连接到服务端");
                    return;
                }

                // 显示打开文件对话框
                OpenFileDialog dialog = new OpenFileDialog();
                dialog.Title = "选择要上传的文件";

                if (dialog.ShowDialog() != true)
                    return;

                string localFile = dialog.FileName;
                string fileName = Path.GetFileName(localFile);

                string remoteDir = GetRemoteUploadDir();
                string remotePath = remoteDir + fileName;

                // 使用分片上传服务
                var uploader = new UploadFileAsync.BaiduPanUploadService();
                await uploader.UploadFileAsync(accessToken, localFile, remotePath);

                MessageBox.Show("上传成功");

                // 刷新文件列表
                LoadFiles();
            }
            catch (Exception ex)
            {
                MessageBox.Show("上传失败：" + ex.Message);
            }
        }

        // ===== 文件列表拖拽放下事件 =====
        // 将文件拖拽到文件列表区域时触发上传
        private async void FileList_Drop(object sender, DragEventArgs e)
        {
            try
            {
                e.Handled = true; // 防止事件冒泡导致窗口重复上传。
                // 检查是否有文件拖入
                if (!e.Data.GetDataPresent(DataFormats.FileDrop))
                    return;

                // 检查是否已登录
                if (string.IsNullOrWhiteSpace(accessToken))
                {
                    MessageBox.Show("尚未连接到服务端");
                    return;
                }

                // 获取拖拽的文件路径数组
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);

                // 从UI获取远端目录
                string remoteDir = GetRemoteUploadDir();

                var uploader = new UploadFileAsync.BaiduPanUploadService();

                // 遍历拖拽的文件（跳过目录）
                foreach (var file in files)
                {
                    // 跳过目录，只上传文件
                    if (Directory.Exists(file))
                        continue;

                    string fileName = Path.GetFileName(file);
                    string remotePath = remoteDir + fileName;

                    // 逐个上传文件
                    await uploader.UploadFileAsync(accessToken, file, remotePath);
                }
                MessageBox.Show("将上传到: " + remoteDir);
                MessageBox.Show("上传完成");

                // 刷新文件列表
                LoadFiles();
            }
            catch (Exception ex)
            {
                MessageBox.Show("上传失败：" + ex.Message);
            }
        }
    }
}
