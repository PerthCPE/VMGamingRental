using System;
using System.Collections.ObjectModel;
using System.Windows;
using VMGamingRental.Helpers;
using VMGamingRental.Models;
using VMGamingRental.Services;

namespace VMGamingRental.ViewModels
{
    public class DashboardViewModel : BaseViewModel
    {
        private readonly DatabaseService _db = new();
        private readonly string _userId;
        private readonly Action<Package> _onRentPackage;

        private bool _isLoading;
        public bool IsLoading { get => _isLoading; set => SetProperty(ref _isLoading, value); }

        public ObservableCollection<ActiveVmInfo> ActiveVMs { get; } = new();
        public ObservableCollection<Package> Packages { get; } = new();
        public ObservableCollection<Game> Games { get; } = new();

        public RelayCommand RefreshCommand { get; }
        public RelayCommand RentPackageCommand { get; }
        public RelayCommand ConnectVMCommand { get; }

        public DashboardViewModel(string userId, Action<Package> onRentPackage)
        {
            _userId = userId;
            _onRentPackage = onRentPackage;

            RefreshCommand = new RelayCommand(async _ => await LoadDataAsync());

            RentPackageCommand = new RelayCommand(param =>
            {
                if (param is Package pkg)
                    _onRentPackage(pkg);
            });

            ConnectVMCommand = new RelayCommand(param =>
            {
                if (param is ActiveVmInfo vm)
                {
                    // Placeholder modal — shows VM connection info
                    MessageBox.Show(
                        $"VM Name: {vm.VmName}\n" +
                        $"Status: {vm.Status}\n" +
                        $"Package: {vm.PackageName}\n" +
                        $"{vm.TimeDisplay}\n\n" +
                        $"━━━━ Connection Details ━━━━\n" +
                        $"IP Address: 192.168.1.{new Random().Next(10, 250)}\n" +
                        $"RDP Port: 3389\n\n" +
                        $"To connect, open Remote Desktop and enter the IP above.\n" +
                        $"Or run: mstsc /v:<ip>:3389",
                        "🎮 VM Connection Info",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            });

            _ = LoadDataAsync();
        }

        private async System.Threading.Tasks.Task LoadDataAsync()
        {
            try
            {
                IsLoading = true;

                var vms = await _db.GetActiveVMs(_userId);
                ActiveVMs.Clear();
                foreach (var vm in vms) ActiveVMs.Add(vm);

                var packages = await _db.GetPackages();
                Packages.Clear();
                foreach (var p in packages) Packages.Add(p);

                var games = await _db.GetGames();
                Games.Clear();
                foreach (var g in games) Games.Add(g);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to load data: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsLoading = false;
            }
        }
    }
}
