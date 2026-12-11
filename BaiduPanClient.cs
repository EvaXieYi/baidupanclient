using System;                     // 系统基础类型
using System.Net.Http;            // HTTP客户端
using System.Text;               // 字符串编码

namespace BaiduPanClient
{
    // HttpResponseMessage的扩展方法类，提供安全的响应内容读取
    public static class HttpResponseExt
    {
        /// <summary>
        /// 安全地读取HTTP响应内容，自动检测字符编码
        /// </summary>
        /// <param name="resp">HTTP响应对象</param>
        /// <returns>响应内容的字符串表示</returns>
        public static async Task<string> ReadAsTextSafeAsync(this HttpResponseMessage resp)
        {
            // 读取响应内容的字节数组
            var bytes = await resp.Content.ReadAsByteArrayAsync();

            // 获取响应头中指定的字符集
            var charset = resp.Content.Headers.ContentType?.CharSet?.Trim()?.Trim('"');

            try
            {
                // 规范化字符集名称
                if (string.Equals(charset, "utf8", StringComparison.OrdinalIgnoreCase))
                    charset = "utf-8";
                if (string.Equals(charset, "gb2312", StringComparison.OrdinalIgnoreCase))
                    charset = "gbk";

                // 根据字符集获取编码对象
                var enc = string.IsNullOrWhiteSpace(charset)
                    ? Encoding.UTF8
                    : Encoding.GetEncoding(charset);

                // 使用对应编码将字节转换为字符串
                return enc.GetString(bytes);
            }
            catch
            {
                // 兜底方案：先尝试UTF-8解码，如果失败再尝试GBK
                try { return Encoding.UTF8.GetString(bytes); }
                catch { return Encoding.GetEncoding("gbk").GetString(bytes); }
            }
        }
    }
}