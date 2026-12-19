using System.Reflection;

[assembly: AssemblyTitle(Brand.FullName)]
[assembly: AssemblyProduct(Brand.FullName)]

static class Brand {
    public const string Name="有度待办";
    public const string FullName=Name+" · 桌面计划与健康提醒";
}
