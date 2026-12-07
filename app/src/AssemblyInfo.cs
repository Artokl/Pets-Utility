using System.Reflection;
[assembly:AssemblyTitle("Pets Utility")]
[assembly:AssemblyProduct("Pets Utility")]
[assembly:AssemblyDescription("Управление питомцами и связкой с Codex Mini")]
[assembly:AssemblyVersion("0.8.3.0")]
[assembly:AssemblyFileVersion("0.8.3.0")]
namespace ShifrDesk {
 public static class ProductInfo {
  public static string Version {get{return typeof(ProductInfo).Assembly.GetName().Version.ToString(3);}}
 }
}
