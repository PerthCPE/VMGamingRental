using System;
using VMGamingRental.Helpers;
using VMGamingRental.Models;

namespace VMGamingRental.ViewModels
{
    public class MainViewModel : BaseViewModel
    {
        private object? _currentView;
        private bool _isLoggedIn;
        private User? _currentUser;
        private string _activeNav = "Dashboard";

        public object? CurrentView { get => _currentView; set => SetProperty(ref _currentView, value); }
        public bool IsLoggedIn { get => _isLoggedIn; set => SetProperty(ref _isLoggedIn, value); }
        public User? CurrentUser { get => _currentUser; set { SetProperty(ref _currentUser, value); OnPropertyChanged(nameof(WelcomeText)); } }
        public string ActiveNav { get => _activeNav; set => SetProperty(ref _activeNav, value); }
        public bool IsAdmin => CurrentUser?.Role == "admin";
        public string WelcomeText => CurrentUser != null ? $"Welcome, {CurrentUser.Username}!" : "";

        public RelayCommand NavDashboardCommand { get; }
        public RelayCommand NavProfileCommand { get; }
        public RelayCommand NavSupportCommand { get; }
        public RelayCommand NavAdminCommand { get; }
        public RelayCommand NavAdminTicketsCommand { get; }
        public RelayCommand NavAdminUsersCommand { get; }
        public RelayCommand LogoutCommand { get; }

        public MainViewModel()
        {
            NavDashboardCommand = new RelayCommand(_ => NavigateTo("Dashboard"));
            NavProfileCommand = new RelayCommand(_ => NavigateTo("Profile"));
            NavSupportCommand = new RelayCommand(_ => NavigateTo("Support"));
            NavAdminCommand = new RelayCommand(_ => NavigateTo("AdminDashboard"));
            NavAdminTicketsCommand = new RelayCommand(_ => NavigateTo("AdminTickets"));
            NavAdminUsersCommand = new RelayCommand(_ => NavigateTo("AdminUsers"));
            LogoutCommand = new RelayCommand(_ =>
            {
                CurrentUser = null;
                IsLoggedIn = false;
                OnPropertyChanged(nameof(IsAdmin));
                NavigateTo("Login");
            });

            // Start at login
            NavigateTo("Login");
        }

        public void NavigateTo(string page, object? parameter = null)
        {
            ActiveNav = page;

            switch (page)
            {
                case "Login":
                    CurrentView = new LoginViewModel(
                        onLoginSuccess: user =>
                        {
                            CurrentUser = user;
                            IsLoggedIn = true;
                            OnPropertyChanged(nameof(IsAdmin));
                            NavigateTo(IsAdmin ? "AdminDashboard" : "Dashboard");
                        },
                        onNavigateToRegister: () => NavigateTo("Register"),
                        onForgotPassword: () => NavigateTo("ForgotPassword"));
                    break;

                case "AdminDashboard":
                    CurrentView = new AdminDashboardViewModel();
                    break;

                case "AdminTickets":
                    CurrentView = new AdminTicketsViewModel();
                    break;

                case "AdminUsers":
                    CurrentView = new AdminUsersViewModel();
                    break;

                case "ForgotPassword":
                    CurrentView = new ForgotPasswordViewModel(
                        onBackToLogin: () => NavigateTo("Login"));
                    break;

                case "Register":
                    CurrentView = new RegisterViewModel(
                        onNavigateToLogin: () => NavigateTo("Login"));
                    break;

                case "Dashboard":
                    if (CurrentUser == null) { NavigateTo("Login"); return; }
                    CurrentView = new DashboardViewModel(
                        CurrentUser.UserId,
                        onRentPackage: pkg => NavigateTo("Rental", pkg));
                    break;

                case "Rental":
                    if (CurrentUser == null || parameter is not Package pkg2) { NavigateTo("Dashboard"); return; }
                    CurrentView = new RentalViewModel(
                        CurrentUser.UserId,
                        pkg2,
                        onRentalComplete: () => NavigateTo("Dashboard"));
                    break;

                case "Profile":
                    if (CurrentUser == null) { NavigateTo("Login"); return; }
                    CurrentView = new ProfileViewModel(CurrentUser);
                    break;

                case "Support":
                    if (CurrentUser == null) { NavigateTo("Login"); return; }
                    CurrentView = new SupportViewModel(CurrentUser.UserId);
                    break;
            }
        }
    }
}
