using System;
using System.Collections.ObjectModel;
using VMGamingRental.Helpers;
using VMGamingRental.Models;
using VMGamingRental.Services;

namespace VMGamingRental.ViewModels
{
    public class ProfileViewModel : BaseViewModel
    {
        private readonly DatabaseService _db = new();
        private readonly User _currentUser;

        private int _selectedTab;
        private bool _isLoading;

        // Password change fields
        private string _currentPassword = string.Empty;
        private string _newPassword = string.Empty;
        private string _confirmPassword = string.Empty;
        private string _passwordMessage = string.Empty;
        private bool _isPasswordSuccess;

        public string Username => _currentUser.Username;
        public string Email => _currentUser.Email;
        public string Phone => _currentUser.Phone;
        public int SelectedTab { get => _selectedTab; set { SetProperty(ref _selectedTab, value); } }
        public bool IsLoading { get => _isLoading; set => SetProperty(ref _isLoading, value); }

        // Password change properties
        public string CurrentPassword { get => _currentPassword; set => SetProperty(ref _currentPassword, value); }
        public string NewPassword { get => _newPassword; set => SetProperty(ref _newPassword, value); }
        public string ConfirmPassword { get => _confirmPassword; set => SetProperty(ref _confirmPassword, value); }
        public string PasswordMessage { get => _passwordMessage; set => SetProperty(ref _passwordMessage, value); }
        public bool IsPasswordSuccess { get => _isPasswordSuccess; set => SetProperty(ref _isPasswordSuccess, value); }

        public ObservableCollection<Rental> RentalHistory { get; } = new();
        public ObservableCollection<Payment> PaymentHistory { get; } = new();

        public ObservableCollection<Rental> FilteredRentalHistory { get; } = new();
        public ObservableCollection<Payment> FilteredPaymentHistory { get; } = new();

        private string _searchQueryRental = string.Empty;
        public string SearchQueryRental
        {
            get => _searchQueryRental;
            set { if (SetProperty(ref _searchQueryRental, value)) FilterRentals(); }
        }

        private string _searchQueryPayment = string.Empty;
        public string SearchQueryPayment
        {
            get => _searchQueryPayment;
            set { if (SetProperty(ref _searchQueryPayment, value)) FilterPayments(); }
        }

        public RelayCommand ShowRentalsCommand { get; }
        public RelayCommand ShowPaymentsCommand { get; }
        public RelayCommand ShowChangePasswordCommand { get; }
        public RelayCommand RefreshCommand { get; }
        public RelayCommand ChangePasswordCommand { get; }

        public ProfileViewModel(User currentUser)
        {
            _currentUser = currentUser;

            ShowRentalsCommand = new RelayCommand(_ => SelectedTab = 0);
            ShowPaymentsCommand = new RelayCommand(_ => SelectedTab = 1);
            ShowChangePasswordCommand = new RelayCommand(_ => { SelectedTab = 2; PasswordMessage = string.Empty; });
            RefreshCommand = new RelayCommand(async _ => await LoadDataAsync());

            ChangePasswordCommand = new RelayCommand(async _ =>
            {
                PasswordMessage = string.Empty;

                if (string.IsNullOrWhiteSpace(CurrentPassword))
                {
                    PasswordMessage = "Please enter your current password.";
                    IsPasswordSuccess = false;
                    return;
                }
                if (string.IsNullOrWhiteSpace(NewPassword) || NewPassword.Length < 6)
                {
                    PasswordMessage = "New password must be at least 6 characters.";
                    IsPasswordSuccess = false;
                    return;
                }
                if (NewPassword != ConfirmPassword)
                {
                    PasswordMessage = "New passwords do not match.";
                    IsPasswordSuccess = false;
                    return;
                }

                var (success, message) = await _db.ChangePasswordFromProfile(_currentUser.UserId, CurrentPassword, NewPassword);
                PasswordMessage = message;
                IsPasswordSuccess = success;

                if (success)
                {
                    CurrentPassword = string.Empty;
                    NewPassword = string.Empty;
                    ConfirmPassword = string.Empty;
                }
            });

            _ = LoadDataAsync();
        }

        private async System.Threading.Tasks.Task LoadDataAsync()
        {
            try
            {
                IsLoading = true;

                var rentals = await _db.GetRentalHistory(_currentUser.UserId);
                RentalHistory.Clear();
                foreach (var r in rentals) RentalHistory.Add(r);

                var payments = await _db.GetPaymentHistory(_currentUser.UserId);
                PaymentHistory.Clear();
                foreach (var p in payments) PaymentHistory.Add(p);

                FilterRentals();
                FilterPayments();
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Failed to load history: {ex.Message}", "Error");
            }
            finally
            {
                IsLoading = false;
            }
        }

        private void FilterRentals()
        {
            FilteredRentalHistory.Clear();
            var query = _searchQueryRental?.ToLower() ?? "";
            foreach (var r in RentalHistory)
            {
                if (string.IsNullOrWhiteSpace(query) ||
                    (r.RentalId != null && r.RentalId.ToLower().Contains(query)) ||
                    (r.PackageName != null && r.PackageName.ToLower().Contains(query)) ||
                    (r.VmName != null && r.VmName.ToLower().Contains(query)) ||
                    (r.Status != null && r.Status.ToLower().Contains(query)) ||
                    (r.CreatedAt.ToString("MMM dd, yyyy").ToLower().Contains(query)))
                {
                    FilteredRentalHistory.Add(r);
                }
            }
        }

        private void FilterPayments()
        {
            FilteredPaymentHistory.Clear();
            var query = _searchQueryPayment?.ToLower() ?? "";
            foreach (var p in PaymentHistory)
            {
                if (string.IsNullOrWhiteSpace(query) ||
                    (p.PaymentId != null && p.PaymentId.ToLower().Contains(query)) ||
                    (p.RentalId != null && p.RentalId.ToLower().Contains(query)) ||
                    (p.PaymentMethod != null && p.PaymentMethod.ToLower().Contains(query)) ||
                    (p.PaymentDate.ToString("MMM dd, yyyy").ToLower().Contains(query)))
                {
                    FilteredPaymentHistory.Add(p);
                }
            }
        }
    }
}
