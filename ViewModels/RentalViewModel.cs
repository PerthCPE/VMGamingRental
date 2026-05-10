using System;
using System.Collections.ObjectModel;
using System.Linq;
using VMGamingRental.Helpers;
using VMGamingRental.Models;
using VMGamingRental.Services;

namespace VMGamingRental.ViewModels
{
    public class RentalViewModel : BaseViewModel
    {
        private readonly DatabaseService _db = new();
        private readonly string _userId;
        private readonly Action _onRentalComplete;

        private Package _selectedPackage = new();
        private int _durationHours = 1;
        private decimal _subtotal;
        private string _paymentMethod = "Credit Card";
        private string _errorMessage = string.Empty;
        private string _successMessage = string.Empty;
        private bool _isLoading;

        private DateTime _startDate = DateTime.Today;
        private string _startTime = "Now";

        public DateTime StartDate { get => _startDate; set => SetProperty(ref _startDate, value); }
        public string StartTime { get => _startTime; set => SetProperty(ref _startTime, value); }

        public ObservableCollection<string> TimeOptions { get; } = new() 
        {
            "Now", "00:00", "01:00", "02:00", "03:00", "04:00", "05:00", "06:00", "07:00", "08:00", "09:00", "10:00", "11:00",
            "12:00", "13:00", "14:00", "15:00", "16:00", "17:00", "18:00", "19:00", "20:00", "21:00", "22:00", "23:00"
        };

        public Package SelectedPackage
        {
            get => _selectedPackage;
            set { SetProperty(ref _selectedPackage, value); CalculateSubtotal(); }
        }

        public int DurationHours
        {
            get => _durationHours;
            set { SetProperty(ref _durationHours, Math.Max(1, value)); CalculateSubtotal(); }
        }

        public decimal Subtotal { get => _subtotal; set => SetProperty(ref _subtotal, value); }
        public string PaymentMethod { get => _paymentMethod; set => SetProperty(ref _paymentMethod, value); }
        public string ErrorMessage { get => _errorMessage; set => SetProperty(ref _errorMessage, value); }
        public string SuccessMessage { get => _successMessage; set => SetProperty(ref _successMessage, value); }
        public bool IsLoading { get => _isLoading; set => SetProperty(ref _isLoading, value); }

        public ObservableCollection<Game> AvailableGames { get; } = new();
        public ObservableCollection<string> PaymentMethods { get; } = new()
        {
            "Credit Card", "Debit Card", "PayPal", "Bank Transfer", "Crypto"
        };

        public RelayCommand ConfirmRentalCommand { get; }
        public RelayCommand GoBackCommand { get; }
        public RelayCommand IncreaseDurationCommand { get; }
        public RelayCommand DecreaseDurationCommand { get; }

        public RentalViewModel(string userId, Package selectedPackage, Action onRentalComplete)
        {
            _userId = userId;
            _onRentalComplete = onRentalComplete;
            SelectedPackage = selectedPackage;

            IncreaseDurationCommand = new RelayCommand(_ => DurationHours++);
            DecreaseDurationCommand = new RelayCommand(_ => { if (DurationHours > 1) DurationHours--; });
            GoBackCommand = new RelayCommand(_ => _onRentalComplete());

            ConfirmRentalCommand = new RelayCommand(async _ =>
            {
                ErrorMessage = string.Empty;
                SuccessMessage = string.Empty;

                try
                {
                    IsLoading = true;
                    var selectedGameIds = AvailableGames
                        .Where(g => g.IsSelected)
                        .Select(g => g.GameId)
                        .ToList();

                    DateTime selectedStartTime;
                    if (StartTime == "Now")
                    {
                        selectedStartTime = DateTime.Now;
                    }
                    else
                    {
                        try
                        {
                            var timeParts = StartTime.Split(':');
                            selectedStartTime = new DateTime(StartDate.Year, StartDate.Month, StartDate.Day, int.Parse(timeParts[0]), int.Parse(timeParts[1]), 0);
                        }
                        catch
                        {
                            ErrorMessage = "Invalid date or time selected.";
                            IsLoading = false;
                            return;
                        }
                    }

                    if (selectedStartTime < DateTime.Now.AddMinutes(-10))
                    {
                        ErrorMessage = "Cannot select a start time in the past.";
                        IsLoading = false;
                        return;
                    }

                    var (success, message) = await _db.CreateRental(
                        _userId,
                        SelectedPackage.PackageId,
                        DurationHours,
                        selectedGameIds,
                        PaymentMethod,
                        selectedStartTime);

                    if (success)
                    {
                        SuccessMessage = message;
                        await System.Threading.Tasks.Task.Delay(2000);
                        _onRentalComplete();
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

            _ = LoadGamesAsync();
            CalculateSubtotal();
        }

        private void CalculateSubtotal()
        {
            Subtotal = SelectedPackage.PackagePerHour * DurationHours;
        }

        private async System.Threading.Tasks.Task LoadGamesAsync()
        {
            try
            {
                var games = await _db.GetGames();
                AvailableGames.Clear();
                foreach (var g in games) AvailableGames.Add(g);
            }
            catch { /* Games loading is optional */ }
        }
    }
}
