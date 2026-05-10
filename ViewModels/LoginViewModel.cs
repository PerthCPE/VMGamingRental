using System;
using System.Windows;
using System.Windows.Controls;
using VMGamingRental.Helpers;
using VMGamingRental.Models;
using VMGamingRental.Services;

namespace VMGamingRental.ViewModels
{
    public class LoginViewModel : BaseViewModel
    {
        private readonly DatabaseService _db = new();
        private readonly Action<User> _onLoginSuccess;
        private readonly Action _onNavigateToRegister;
        private readonly Action _onForgotPassword;

        private string _username = string.Empty;
        private string _errorMessage = string.Empty;
        private bool _isLoading;

        public string Username { get => _username; set => SetProperty(ref _username, value); }
        public string ErrorMessage { get => _errorMessage; set => SetProperty(ref _errorMessage, value); }
        public bool IsLoading { get => _isLoading; set => SetProperty(ref _isLoading, value); }

        public RelayCommand LoginCommand { get; }
        public RelayCommand NavigateToRegisterCommand { get; }
        public RelayCommand ForgotPasswordCommand { get; }

        public LoginViewModel(Action<User> onLoginSuccess, Action onNavigateToRegister, Action onForgotPassword)
        {
            _onLoginSuccess = onLoginSuccess;
            _onNavigateToRegister = onNavigateToRegister;
            _onForgotPassword = onForgotPassword;

            LoginCommand = new RelayCommand(async (param) =>
            {
                ErrorMessage = string.Empty;
                if (string.IsNullOrWhiteSpace(Username))
                {
                    ErrorMessage = "Please enter your username or email.";
                    return;
                }

                // Get password from PasswordBox (passed as CommandParameter)
                string password = string.Empty;
                if (param is PasswordBox pb) password = pb.Password;
                if (string.IsNullOrEmpty(password))
                {
                    ErrorMessage = "Please enter your password.";
                    return;
                }

                try
                {
                    IsLoading = true;
                    var user = await _db.AuthenticateUser(Username, password);
                    if (user != null)
                    {
                        _onLoginSuccess(user);
                    }
                    else
                    {
                        ErrorMessage = "Invalid username or password.";
                    }
                }
                catch (Exception ex)
                {
                    ErrorMessage = $"Connection error: {ex.Message}";
                }
                finally
                {
                    IsLoading = false;
                }
            });

            NavigateToRegisterCommand = new RelayCommand(_ => _onNavigateToRegister());
            ForgotPasswordCommand = new RelayCommand(_ => _onForgotPassword());
        }
    }
}
