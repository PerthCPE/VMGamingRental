using System.Windows;
using System.Windows.Controls;
using VMGamingRental.ViewModels;

namespace VMGamingRental.Views
{
    public partial class ProfileView : UserControl
    {
        public ProfileView()
        {
            InitializeComponent();
        }

        private void ChangePasswordBtn_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is ProfileViewModel vm)
            {
                // Pass PasswordBox values to ViewModel (PasswordBox cannot be bound directly in WPF)
                vm.CurrentPassword = CurrentPwBox.Password;
                vm.NewPassword = NewPwBox.Password;
                vm.ConfirmPassword = ConfirmPwBox.Password;

                vm.ChangePasswordCommand.Execute(null);

                // Clear the fields on success
                if (vm.IsPasswordSuccess)
                {
                    CurrentPwBox.Clear();
                    NewPwBox.Clear();
                    ConfirmPwBox.Clear();
                }
            }
        }
    }
}
