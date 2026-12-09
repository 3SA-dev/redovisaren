using System.Windows;
using Redovisaren.App.Resources;

namespace Redovisaren.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Title = Strings.AppTitle;
        Heading.Text = Strings.WelcomeHeading;
        Body.Text = Strings.WelcomeText;
    }
}
