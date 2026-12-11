using BaiduPanClient;                 // 引用主项目的数据模型
using Newtonsoft.Json;                // JSON序列化/反序列化
using Newtonsoft.Json.Linq;           // JSON对象操作
using System;                         // 系统基础类型
using System.Collections.Generic;     // 集合类型
using System.IO;                      // 文件操作
using System.Net.Http;                // HTTP客户端
using System.Security.Cryptography;   // 加密算法（MD5）
using System.Text;                    // 字符串处理
using System.Threading.Tasks;         // 异步编程

namespace UploadFileAsync
{
    /// <summary>
    /// 百度网盘分片上传服务类
    /// 支持大文件分片上传；不支持跨进程断点续传。
    /// </summary>
    public class BaiduPanUploadService
    {
        // 分片大小：4MB（百度网盘要求的固定分片大小）
        private const int SliceSize = 4 * 1024 * 1024;

        // HTTP客户端，用于发送请求
        private readonly HttpClient _http = new HttpClient();

        /// <summary>
        /// 异步上传文件到百度网盘
        /// </summary>
        /// <param name="accessToken">访问令牌</param>
        /// <param name="localFilePath">本地文件的完整路径</param>
        /// <param name="remotePath">远程存储路径</param>
        /// <returns>创建文件后返回的JSON对象</returns>
        public async Task<JObject> UploadFileAsync(string accessToken, string localFilePath, string remotePath)
        {
            accessToken = await new AuthService().GetAccessTokenAsync();
            // 验证远程路径格式
            if (string.IsNullOrWhiteSpace(remotePath))
                throw new Exception("remotePath 不能为空");

            // 获取本地文件信息
            var fileInfo = new FileInfo(localFilePath);
            long size = fileInfo.Length;
            if (size == 0) throw new InvalidOperationException("暂不支持上传空文件。");

            // 步骤1：计算每个分片的MD5值，组成block_list
            var blockList = await CalcSliceMd5ListAsync(localFilePath);

            // 步骤2：预上传（precreate），获取uploadid
            var pre = await PrecreateAsync(accessToken, remotePath, size, blockList);
            string? uploadId = pre.Value<string>("uploadid");
            if (string.IsNullOrWhiteSpace(uploadId))
                throw new Exception("预上传未返回 uploadid：" + pre.ToString());

            // 步骤3：分片上传（superfile2 upload）
            await UploadSlicesAsync(accessToken, localFilePath, remotePath, uploadId, blockList.Count);

            // 步骤4：创建文件（create），完成上传流程
            var created = await CreateAsync(accessToken, remotePath, size, uploadId, blockList);

            return created;
        }

        /// <summary>
        /// 计算文件所有分片的MD5值列表
        /// </summary>
        /// <param name="filePath">文件路径</param>
        /// <returns>MD5值列表</returns>
        private async Task<List<string>> CalcSliceMd5ListAsync(string filePath)
        {
            var list = new List<string>();
            using var fs = File.OpenRead(filePath);

            byte[] buffer = new byte[SliceSize];
            int read;
            // 按分片大小循环读取文件，每次读取一个分片
            while ((read = await fs.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false)) > 0)
            {
                // 对读取的分片数据计算MD5
                using var md5 = MD5.Create();
                var hash = md5.ComputeHash(buffer, 0, read);
                list.Add(ToHex(hash));
            }
            return list;
        }

        /// <summary>
        /// 将字节数组转换为十六进制字符串
        /// </summary>
        private static string ToHex(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (var b in bytes) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }

        /// <summary>
        /// 预上传接口，创建一个分片上传任务
        /// </summary>
        private async Task<JObject> PrecreateAsync(string accessToken, string path, long size, List<string> blockList)
        {
            // 注意：block_list需要是JSON数组格式的字符串
            var url = "https://pan.baidu.com/rest/2.0/xpan/file?method=precreate"
                      + "&access_token=" + Uri.EscapeDataString(accessToken);

            var form = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string,string>("path", path),                                   // 远程文件路径
                new KeyValuePair<string,string>("size", size.ToString()),                       // 文件大小
                new KeyValuePair<string,string>("isdir", "0"),                                 // 非目录（是文件）
                new KeyValuePair<string,string>("autoinit", "1"),                               // 自动初始化分片
                new KeyValuePair<string,string>("block_list", JsonConvert.SerializeObject(blockList)), // 分片MD5列表
            });

            using var resp = await _http.PostAsync(url, form);

            string json = await resp.Content.ReadAsStringAsync();
            var obj = JObject.Parse(json);

            // 检查返回的错误码，0表示成功
            if (obj["errno"] != null && obj.Value<int>("errno") != 0)
                throw new Exception("precreate 失败：" + json);

            return obj;
        }

        /// <summary>
        /// 分片上传，将每个分片上传到百度PCS服务器
        /// </summary>
        private async Task UploadSlicesAsync(string accessToken, string localPath, string remotePath, string uploadId, int sliceCount)
        {
            using var fs = File.OpenRead(localPath);

            // 遍历每个分片，依次上传
            for (int partSeq = 0; partSeq < sliceCount; partSeq++)
            {
                byte[] buf = new byte[SliceSize];
                int read = await fs.ReadAtLeastAsync(buf, buf.Length, throwOnEndOfStream: false);

                accessToken = await new AuthService().GetAccessTokenAsync();
                // 构建分片上传URL
                var url = "https://d.pcs.baidu.com/rest/2.0/pcs/superfile2?method=upload"
                          + "&access_token=" + Uri.EscapeDataString(accessToken)
                          + "&type=tmpfile"                                                    // 临时文件类型
                          + "&path=" + Uri.EscapeDataString(remotePath)
                          + "&uploadid=" + Uri.EscapeDataString(uploadId)
                          + "&partseq=" + partSeq;                                            // 分片序号

                // 构建Multipart表单数据
                using var content = new MultipartFormDataContent();
                content.Add(new ByteArrayContent(buf, 0, read), "file", "blob");

                using var resp = await _http.PostAsync(url, content);
                var json = await resp.ReadAsTextSafeAsync();

                // 检查HTTP状态码
                if (!resp.IsSuccessStatusCode)
                    throw new Exception($"HTTP {(int)resp.StatusCode}: {json}");

                var obj = JObject.Parse(json);

                // 检查业务错误码，成功时通常返回md5值，失败时有errno
                if (obj["errno"] != null && obj.Value<int>("errno") != 0)
                    throw new Exception($"upload 分片{partSeq}失败：" + json);
            }
        }

        /// <summary>
        /// 创建文件，通知百度网盘分片上传已完成
        /// </summary>
        private async Task<JObject> CreateAsync(string accessToken, string path, long size, string uploadId, List<string> blockList)
        {
            accessToken = await new AuthService().GetAccessTokenAsync();
            var url = "https://pan.baidu.com/rest/2.0/xpan/file?method=create"
                      + "&access_token=" + Uri.EscapeDataString(accessToken);

            var form = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string,string>("path", path),                                   // 远程文件路径
                new KeyValuePair<string,string>("size", size.ToString()),                       // 文件大小
                new KeyValuePair<string,string>("isdir", "0"),                                 // 非目录
                new KeyValuePair<string,string>("uploadid", uploadId),                          // 上传任务ID
                new KeyValuePair<string,string>("block_list", JsonConvert.SerializeObject(blockList)), // 分片MD5列表
                new KeyValuePair<string,string>("rtype", "1"),                                  // 1: 同名文件覆盖
            });

            using var resp = await _http.PostAsync(url, form);
            var json = await resp.Content.ReadAsStringAsync();
            var obj = JObject.Parse(json);

            if (obj["errno"] != null && obj.Value<int>("errno") != 0)
                throw new Exception("create 失败：" + json);

            return obj;
        }
    }
}
