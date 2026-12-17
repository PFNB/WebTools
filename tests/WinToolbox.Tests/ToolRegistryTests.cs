using System.Windows;
using WinToolbox.Core;
using Xunit;

namespace WinToolbox.Tests;

public class ToolRegistryTests
{
    [Fact]
    public void Registry_Contains_Exactly_102_Unique_Tools_With_Exact_Category_Counts()
    {
        var all = ToolRegistry.All;
        Assert.Equal(102, all.Count);
        Assert.Equal(102, all.Select(t => t.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(102, all.Select(t => t.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        Assert.Equal(15, ToolRegistry.ByCategory(ToolCategory.Video).Count());
        Assert.Equal(5, ToolRegistry.ByCategory(ToolCategory.Audio).Count());
        Assert.Equal(13, ToolRegistry.ByCategory(ToolCategory.Images).Count());
        Assert.Equal(23, ToolRegistry.ByCategory(ToolCategory.Docs).Count());
        Assert.Equal(9, ToolRegistry.ByCategory(ToolCategory.TextSpeech).Count());
        Assert.Equal(5, ToolRegistry.ByCategory(ToolCategory.Files).Count());
        Assert.Equal(18, ToolRegistry.ByCategory(ToolCategory.Windows).Count());
        Assert.Equal(14, ToolRegistry.ByCategory(ToolCategory.Developer).Count());
    }

    [Fact]
    public void All_102_Tool_Views_Instantiate_Cleanly_On_STA_Thread()
    {
        Exception? failure = null;
        int instantiated = 0;

        var thread = new Thread(() =>
        {
            try
            {
                if (Application.Current == null)
                {
                    var app = new Application();
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary
                    {
                        Source = new Uri("pack://application:,,,/WebTools;component/Theme/LightTheme.xaml", UriKind.Absolute)
                    });
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary
                    {
                        Source = new Uri("pack://application:,,,/WebTools;component/Theme/Controls.xaml", UriKind.Absolute)
                    });
                }

                foreach (var tool in ToolRegistry.All)
                {
                    var preview = ToolPreviewFactory.CreatePreview(tool);
                    Assert.NotNull(preview);
                    var view = tool.CreateView();
                    Assert.NotNull(view);
                    instantiated++;
                }
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(failure);
        Assert.Equal(102, instantiated);
    }
}
