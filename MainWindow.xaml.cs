using System.Windows;
using VMGamingRental.ViewModels;

namespace VMGamingRental
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            DataContext = new MainViewModel();
        }
    }
}