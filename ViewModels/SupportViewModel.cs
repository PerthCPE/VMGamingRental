using System;
using System.Collections.ObjectModel;
using VMGamingRental.Helpers;
using VMGamingRental.Models;
using VMGamingRental.Services;

namespace VMGamingRental.ViewModels
{
    public class SupportViewModel : BaseViewModel
    {
        private readonly DatabaseService _db = new();
        private readonly string _userId;

        private string _issueText = string.Empty;
        private string _errorMessage = string.Empty;
        private string _successMessage = string.Empty;
        private bool _isLoading;
        private SupportTicket? _selectedTicket;

        public string IssueText { get => _issueText; set => SetProperty(ref _issueText, value); }
        public string ErrorMessage { get => _errorMessage; set => SetProperty(ref _errorMessage, value); }
        public string SuccessMessage { get => _successMessage; set => SetProperty(ref _successMessage, value); }
        public bool IsLoading { get => _isLoading; set => SetProperty(ref _isLoading, value); }
        public SupportTicket? SelectedTicket { get => _selectedTicket; set => SetProperty(ref _selectedTicket, value); }

        public ObservableCollection<SupportTicket> Tickets { get; } = new();

        public RelayCommand SubmitTicketCommand { get; }
        public RelayCommand RefreshCommand { get; }
        public RelayCommand OpenTicketCommand { get; }
        public RelayCommand CloseTicketCommand { get; }
        public RelayCommand DeleteTicketCommand { get; }

        public SupportViewModel(string userId)
        {
            _userId = userId;

            SubmitTicketCommand = new RelayCommand(async _ =>
            {
                ErrorMessage = string.Empty;
                SuccessMessage = string.Empty;

                if (string.IsNullOrWhiteSpace(IssueText))
                {
                    ErrorMessage = "Please describe your issue.";
                    return;
                }

                try
                {
                    IsLoading = true;
                    var (success, message) = await _db.CreateTicket(_userId, IssueText);
                    if (success)
                    {
                        SuccessMessage = message;
                        IssueText = string.Empty;
                        await LoadTicketsAsync();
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

            RefreshCommand = new RelayCommand(async _ => await LoadTicketsAsync());

            OpenTicketCommand = new RelayCommand(param => {
                if (param is SupportTicket t) SelectedTicket = t;
            });
            CloseTicketCommand = new RelayCommand(_ => SelectedTicket = null);
            DeleteTicketCommand = new RelayCommand(async param =>
            {
                if (param is SupportTicket ticket)
                {
                    await _db.DeleteTicket(ticket.TicketId, _userId);
                    SelectedTicket = null;
                    await LoadTicketsAsync();
                }
            });

            _ = LoadTicketsAsync();
        }

        private async System.Threading.Tasks.Task LoadTicketsAsync()
        {
            try
            {
                var tickets = await _db.GetTickets(_userId);
                Tickets.Clear();
                foreach (var t in tickets) Tickets.Add(t);
            }
            catch { /* Silent fail for refresh */ }
        }
    }
}
