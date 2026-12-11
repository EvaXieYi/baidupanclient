// 百度网盘客户端命名空间
namespace BaiduPanClient
{
    // 文件项实体类，用于存储文件/文件夹的元数据
    public class FileItem
    {
        // 文件在百度云盘的唯一标识符（fs_id），下载文件时必须
        public long FsId { get; set; }

        // 是否为目录的标记（1=目录，0=文件），进入目录时必须判断
        public int IsDir { get; set; }

        // 文件或文件夹的名称
        public string Name { get; set; } = "";

        // 文件类型（文件夹或文件）
        public string Type { get; set; } = "";

        // 文件大小（文件夹显示"-"）
        public string Size { get; set; } = "";

        // 文件在网盘中的完整路径
        public string Path { get; set; } = "";

        // 是否为文件夹的便捷属性（根据IsDir判断）
        public bool IsFolder => IsDir == 1;
    }
}
