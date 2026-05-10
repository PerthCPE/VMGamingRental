using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using VMGamingRental.Helpers;
using VMGamingRental.Models;
using VMGamingRental.Services;

namespace VMGamingRental.ViewModels
{
    public class AdminUsersViewModel : BaseViewModel
    {
        private readonly DatabaseService _db = new();
        private bool _isLoading;
        private User? _selectedUser;
        private string _editEmail = string.Empty;
        private string _editPhone = string.Empty;
        private string _editRole = string.Empty;
        private string _resetPassword = string.Empty;
        private string _message = string.Empty;
        private bool _isMessageSuccess;
        private string _searchQuery = string.Empty;
        private System.Collections.Generic.List<User> _allUsers = new();

        public bool IsLoading { get => _isLoading; set => SetProperty(ref _isLoading, value); }
        public User? SelectedUser 
        { 
            get => _selectedUser; 
            set 
            { 
                SetProperty(ref _selectedUser, value); 
                if (value != null)
                {
                    EditEmail = value.Email;
                    EditPhone = value.Phone;
                    EditRole = value.Role;
                    ResetPassword = string.Empty;
                    Message = string.Empty;
                }
            } 
        }
        public string EditEmail { get => _editEmail; set => SetProperty(ref _editEmail, value); }
        public string EditPhone { get => _editPhone; set => SetProperty(ref _editPhone, value); }
        public string EditRole { get => _editRole; set => SetProperty(ref _editRole, value); }
        public string ResetPassword { get => _resetPassword; set => SetProperty(ref _resetPassword, value); }
        public string Message { get => _message; set => SetProperty(ref _message, value); }
        public bool IsMessageSuccess { get => _isMessageSuccess; set => SetProperty(ref _isMessageSuccess, value); }
        public string SearchQuery
        {
            get => _searchQuery;
            set
            {
                if (SetProperty(ref _searchQuery, value))
                    FilterUsers();
            }
        }

        public ObservableCollection<User> Users { get; } = new();
        public ObservableCollection<string> RoleOptions { get; } = new() { "user", "admin" };

        public RelayCommand RefreshCommand { get; }
        public RelayCommand OpenUserCommand { get; }
        public RelayCommand CloseUserCommand { get; }
        public RelayCommand SaveUserCommand { get; }
        public RelayCommand ResetPasswordCommand { get; }

        public AdminUsersViewModel()
        {
            RefreshCommand = new RelayCommand(async _ => await LoadDataAsync());
            OpenUserCommand = new RelayCommand(param =>
            {
                if (param is User user) SelectedUser = user;
            });
            CloseUserCommand = new RelayCommand(_ => { SelectedUser = null; Message = string.Empty; });
            SaveUserCommand = new RelayCommand(async _ =>
            {
                if (SelectedUser == null) return;
                var (success, msg) = await _db.AdminUpdateUser(SelectedUser.UserId, EditEmail, EditPhone, EditRole);
                Message = msg;
                IsMessageSuccess = success;
                if (success) await LoadDataAsync();
            });
            ResetPasswordCommand = new RelayCommand(async _ =>
            {
                if (SelectedUser == null || string.IsNullOrWhiteSpace(ResetPassword))
                {
                    Message = "Please enter a new password.";
                    IsMessageSuccess = false;
                    return;
                }
                if (ResetPassword.Length < 6)
                {
                    Message = "Password must be at least 6 characters.";
                    IsMessageSuccess = false;
                    return;
                }
                var (success, msg) = await _db.AdminResetUserPassword(SelectedUser.UserId, ResetPassword);
                Message = msg;
                IsMessageSuccess = success;
                if (success) ResetPassword = string.Empty;
            });

            _ = LoadDataAsync();
        }

        private async Task LoadDataAsync()
        {
            IsLoading = true;
            try
            {
                _allUsers = await _db.GetAllUsers();
                FilterUsers();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Admin users load error: {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        private void FilterUsers()
        {
            Users.Clear();
            var query = _searchQuery?.ToLower() ?? "";
            foreach (var u in _allUsers)
            {
                if (!string.IsNullOrWhiteSpace(query) &&
                    !u.Username.ToLower().Contains(query) &&
                    !u.Email.ToLower().Contains(query))
                    continue;
                Users.Add(u);
            }
        }
    }
}
