using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using VMGamingRental.Helpers;
using VMGamingRental.Models;
using VMGamingRental.Services;

namespace VMGamingRental.ViewModels
{
    public class AdminDashboardViewModel : BaseViewModel
    {
        private readonly DatabaseService _db = new();
        private int _totalUsers;
        private int _activeVMs;
        private int _openTickets;
        private Vm? _selectedVM;
        private bool _isLoading;
        private string _selectedVMStatus = string.Empty;

        public int TotalUsers { get => _totalUsers; set => SetProperty(ref _totalUsers, value); }
        public int ActiveVMs { get => _activeVMs; set => SetProperty(ref _activeVMs, value); }
        public int OpenTickets { get => _openTickets; set => SetProperty(ref _openTickets, value); }
        public Vm? SelectedVM { get => _selectedVM; set { SetProperty(ref _selectedVM, value); if (value != null) SelectedVMStatus = value.Status; } }
        public bool IsLoading { get => _isLoading; set => SetProperty(ref _isLoading, value); }
        public string SelectedVMStatus { get => _selectedVMStatus; set => SetProperty(ref _selectedVMStatus, value); }

        private string _searchQuery = string.Empty;
        public string SearchQuery
        {
            get => _searchQuery;
            set
            {
                if (SetProperty(ref _searchQuery, value))
                    FilterVMs();
            }
        }

        public ObservableCollection<Vm> AllVMs { get; } = new();
        public ObservableCollection<Vm> FilteredVMs { get; } = new();
        public ObservableCollection<string> VMStatusOptions { get; } = new() { "Available", "InUse", "Pending", "Maintenance", "Offline" };

        public RelayCommand RefreshCommand { get; }
        public RelayCommand OpenVMCommand { get; }
        public RelayCommand CloseVMCommand { get; }
        public RelayCommand SaveVMStatusCommand { get; }

        public AdminDashboardViewModel()
        {
            RefreshCommand = new RelayCommand(async _ => await LoadDataAsync());
            OpenVMCommand = new RelayCommand(param =>
            {
                if (param is Vm vm) SelectedVM = vm;
            });
            CloseVMCommand = new RelayCommand(_ => SelectedVM = null);
            SaveVMStatusCommand = new RelayCommand(async _ =>
            {
                if (SelectedVM != null && !string.IsNullOrEmpty(SelectedVMStatus))
                {
                    await _db.UpdateVMStatus(SelectedVM.VmId, SelectedVMStatus);
                    SelectedVM = null;
                    await LoadDataAsync();
                }
            });

            _ = LoadDataAsync();
        }

        private async Task LoadDataAsync()
        {
            IsLoading = true;
            try
            {
                TotalUsers = await _db.GetTotalUserCount();
                ActiveVMs = await _db.GetActiveVMCount();
                OpenTickets = await _db.GetPendingTicketCount();

                var vms = await _db.GetAllVMs();
                AllVMs.Clear();
                foreach (var v in vms) AllVMs.Add(v);

                FilterVMs();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Admin load error: {ex.Message}\n{ex.StackTrace}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        private void FilterVMs()
        {
            FilteredVMs.Clear();
            var query = _searchQuery?.ToLower() ?? "";
            foreach (var vm in AllVMs)
            {
                if (string.IsNullOrWhiteSpace(query) ||
                    (vm.VmId != null && vm.VmId.ToLower().Contains(query)) ||
                    (vm.VmName != null && vm.VmName.ToLower().Contains(query)) ||
                    (vm.Status != null && vm.Status.ToLower().Contains(query)))
                {
                    FilteredVMs.Add(vm);
                }
            }
        }
    }
}
