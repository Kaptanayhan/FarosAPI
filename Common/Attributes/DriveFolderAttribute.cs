// Path: FarosAPI.WebApi/Common/Attributes/DriveFolderAttribute.cs
using System;

namespace FarosAPI.WebApi.Common.Attributes
{
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class DriveFolderAttribute : Attribute
    {
        public string Category { get; }
        public string EntityKey { get; set; }
        public string NameProperty { get; set; }
        public string[] DefaultSubFolders { get; }

        public DriveFolderAttribute(string category, params string[] defaultSubFolders)
        {
            if (string.IsNullOrWhiteSpace(category))
                throw new ArgumentException("Drive kategori adı boş olamaz.", nameof(category));

            Category = category.Trim();
            DefaultSubFolders = defaultSubFolders ?? Array.Empty<string>();
        }
    }
}