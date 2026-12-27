namespace HiTechCloud.VisualStudio.ToolWindow;

using Microsoft.VisualStudio.Extensibility.UI;

/// <summary>Remote UI control; the XAML template is the embedded resource of the same name.</summary>
internal sealed class HiTechCloudToolWindowControl : RemoteUserControl
{
    public HiTechCloudToolWindowControl(HiTechCloudToolWindowData dataContext)
        : base(dataContext)
    {
        this.ResourceDictionaries.AddEmbeddedResource("HiTechCloud.VisualStudio.ToolWindow.XamlResources.xaml");
    }
}
