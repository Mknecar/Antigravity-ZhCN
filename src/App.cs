using System;
using System.Windows;
using System.Reflection;
using System.Runtime.InteropServices;
[assembly: AssemblyTitle("Antigravity 中文补全 2.0")]
[assembly: AssemblyProduct("Antigravity ZhCN")]
[assembly: AssemblyCompany("AntigravityZhcn Contributors")]
[assembly: AssemblyDescription("Antigravity 窗口汉化、离线补译和中文设置指引")]
[assembly: AssemblyVersion("2.0.0.0")]
[assembly: AssemblyFileVersion("2.0.0.0")]
[assembly: AssemblyInformationalVersion("2.0.0-preview.2")]
[assembly: ComVisible(false)]
namespace Yiban
{
    public static class App
    {
        [STAThread]
        public static int Main(){
            try{
                var app=new Application {ShutdownMode=ShutdownMode.OnMainWindowClose};
                var view=new View(s=>Clipboard.SetText(s,TextDataFormat.UnicodeText));
                app.MainWindow=view.Window;
                view.Window.Loaded+=async delegate{await view.Scan(null);};
                return app.Run(view.Window);
            }
            catch(Exception ex){
                MessageBox.Show("Antigravity 中文补全未能打开。请确认已安装 Windows .NET Framework 4.8，并重新解压完整文件。\n"+
                    "错误类别 "+ex.GetType().Name,"Antigravity 中文补全",MessageBoxButton.OK,MessageBoxImage.Warning);
                return 1;
            }
        }
    }
}
