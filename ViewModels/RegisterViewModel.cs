using System;
using System.Windows;
using System.Windows.Controls;
using VMGamingRental.Helpers;
using VMGamingRental.Services;

namespace VMGamingRental.ViewModels
{
    public class RegisterViewModel : BaseViewModel
    {
        private readonly DatabaseService _db = new();
        private readonly Action _onNavigateToLogin;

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

        public RelayCommand RegisterCommand { get; }
        public RelayCommand NavigateToLoginCommand { get; }

        public RegisterViewModel(Action onNavigateToLogin)
        {
            _onNavigateToLogin = onNavigateToLogin;

            RegisterCommand = new RelayCommand(async (param) =>
            {
                ErrorMessage = string.Empty;
                SuccessMessage = string.Empty;

                // Validate fields
                if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Phone))
                {
                    ErrorMessage = "All fields are required.";
                    return;
                }

                // Get passwords from the StackPanel passed as parameter
                string password = string.Empty;
                string confirmPassword = string.Empty;
                if (param is object[] boxes && boxes.Length == 2)
                {
                    if (boxes[0] is PasswordBox pb1) password = pb1.Password;
                    if (boxes[1] is PasswordBox pb2) confirmPassword = pb2.Password;
                }

                if (string.IsNullOrEmpty(password) || password.Length < 6)
                {
                    ErrorMessage = "Password must be at least 6 characters.";
                    return;
                }
                if (password != confirmPassword)
                {
                    ErrorMessage = "Passwords do not match.";
                    return;
                }

                try
                {
                    IsLoading = true;
                    var (success, message) = await _db.RegisterUser(Username, Email, Phone, password);
                    if (success)
                    {
                        SuccessMessage = message;
                        // Navigate to login after short delay
                        await System.Threading.Tasks.Task.Delay(1500);
                        _onNavigateToLogin();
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

            NavigateToLoginCommand = new RelayCommand(_ => _onNavigateToLogin());
        }
    }
}
