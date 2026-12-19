using System.Windows;
using System.Windows.Media;

namespace ServiceBuilder.Views;

public partial class CtwPreviewWindow : Window
{
    public CtwPreviewWindow(ImageSource image, string title)
    {
        InitializeComponent();
        Picture.Source = image;
        Title = "FCC Service Builder - " + title;
    }
}
