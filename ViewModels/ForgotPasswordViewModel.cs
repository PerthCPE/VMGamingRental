using System;
using System.Windows.Controls;
using VMGamingRental.Helpers;
using VMGamingRental.Services;

namespace VMGamingRental.ViewModels
{
    public class ForgotPasswordViewModel : BaseViewModel
    {
        private readonly DatabaseService _db = new();
        private readonly Action _onBackToLogin;

        private string _username = string.Empty;
        private string _email = string.Empty;
        private string _phone = string.Empty;
        private string _errorMessage = string.Empty;
        private string _successMessage = string.Empty;
        private bool _isLoading;

        public string Username { get => _username; set => SetProperty(ref _username, value); }
        public string Email { get => _email; set => SetProperty(ref _email, value); }
        public string Phone { get => _phone; set => SetProperty(ref _phone, value); }
        public string ErrorMessage { get => _errorMessage; set => SetProperty(ref _errorMessage, value); }
        public string SuccessMessage { get => _successMessage; set => SetProperty(ref _successMessage, value); }
        public bool IsLoading { get => _isLoading; set => SetProperty(ref _isLoading, value); }

        public RelayCommand ResetPasswordCommand { get; }
        public RelayCommand BackToLoginCommand { get; }

        public ForgotPasswordViewModel(Action onBackToLogin)
        {
            _onBackToLogin = onBackToLogin;

            BackToLoginCommand = new RelayCommand(_ => _onBackToLogin());

            ResetPasswordCommand = new RelayCommand(async (param) =>
            {
                ErrorMessage = string.Empty;
                SuccessMessage = string.Empty;

                if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Phone))
                {
                    ErrorMessage = "All identity fields are required.";
                    return;
                }

                // Get passwords from MultiBinding parameter
                string newPassword = string.Empty;
                string confirmPassword = string.Empty;
                if (param is object[] boxes && boxes.Length == 2)
                {
                    if (boxes[0] is PasswordBox pb1) newPassword = pb1.Password;
                    if (boxes[1] is PasswordBox pb2) confirmPassword = pb2.Password;
                }

                if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 6)
                {
                    ErrorMessage = "New password must be at least 6 characters.";
                    return;
                }
                if (newPassword != confirmPassword)
                {
                    ErrorMessage = "Passwords do not match.";
                    return;
                }

                try
                {
                    IsLoading = true;
                    var (success, message) = await _db.ResetPassword(Username, Email, Phone, newPassword);
                    if (success)
                    {
                        SuccessMessage = message;
                        await System.Threading.Tasks.Task.Delay(2000);
                        _onBackToLogin();
                    }
                    else
                    {
                        ErrorMessage = message;
                    }
                }
                catch (Exception ex)
                {
                    ErrorMessage = $"Error: {ex.Message}";
                }
                finally
                {
                    IsLoading = false;
                }
            });
        }
    }
}
