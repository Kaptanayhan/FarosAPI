using System;

namespace FarosAPI.WebApi.BusinessObjects.Attributes
{
    [AttributeUsage(AttributeTargets.Class)]
    public class FolderEnabledAttribute : Attribute
    {
        public string DisplayName { get; }
        public FolderEnabledAttribute(string displayName) => DisplayName = displayName;
    }

    [AttributeUsage(AttributeTargets.Property)]
    public class PathFieldAttribute : Attribute
    {
        public string Label { get; }
        public PathFieldAttribute(string label) => Label = label;
    }
}