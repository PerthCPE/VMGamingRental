using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using VMGamingRental.Helpers;
using VMGamingRental.Models;
using VMGamingRental.Services;

namespace VMGamingRental.ViewModels
{
    public class AdminTicketsViewModel : BaseViewModel
    {
        private readonly DatabaseService _db = new();
        private SupportTicket? _selectedTicket;
        private bool _isLoading;
        private string _replyText = string.Empty;
        private string _searchQuery = string.Empty;
        private System.Collections.Generic.List<SupportTicket> _allLoadedTickets = new();

        public SupportTicket? SelectedTicket { get => _selectedTicket; set => SetProperty(ref _selectedTicket, value); }
        public bool IsLoading { get => _isLoading; set => SetProperty(ref _isLoading, value); }
        public string ReplyText { get => _replyText; set => SetProperty(ref _replyText, value); }
        public string SearchQuery 
        { 
            get => _searchQuery; 
            set 
            { 
                if (SetProperty(ref _searchQuery, value)) 
                { 
                    FilterTickets(); 
                } 
            } 
        }

        // Active (Pending/Open) tickets
        public ObservableCollection<SupportTicket> ActiveTickets { get; } = new();
        // Resolved tickets (History)
        public ObservableCollection<SupportTicket> TicketHistory { get; } = new();

        public RelayCommand RefreshCommand { get; }
        public RelayCommand OpenTicketCommand { get; }
        public RelayCommand CloseTicketCommand { get; }
        public RelayCommand ResolveTicketCommand { get; }

        public AdminTicketsViewModel()
        {
            RefreshCommand = new RelayCommand(async _ => await LoadDataAsync());
            OpenTicketCommand = new RelayCommand(param =>
            {
                if (param is SupportTicket ticket)
                {
                    SelectedTicket = ticket;
                    ReplyText = string.Empty;
                }
            });
            CloseTicketCommand = new RelayCommand(_ => { SelectedTicket = null; ReplyText = string.Empty; });
            ResolveTicketCommand = new RelayCommand(async param =>
            {
                if (param is SupportTicket ticket && !string.IsNullOrWhiteSpace(ReplyText))
                {
                    await _db.ResolveTicketWithReply(ticket.TicketId, ReplyText.Trim());
                    SelectedTicket = null;
                    ReplyText = string.Empty;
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
                _allLoadedTickets = await _db.GetAllTickets();
                FilterTickets();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Admin tickets load error: {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        private void FilterTickets()
        {
            ActiveTickets.Clear();
            TicketHistory.Clear();

            var query = _searchQuery?.ToLower() ?? "";

            foreach (var t in _allLoadedTickets)
            {
                if (!string.IsNullOrWhiteSpace(query) && 
                    !t.UserId.ToLower().Contains(query))
                {
                    continue; // skip if doesn't match search
                }

                if (t.Status == "Resolved")
                    TicketHistory.Add(t);
                else
                    ActiveTickets.Add(t);
            }
        }
    }
}
