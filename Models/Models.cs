using System;

namespace VMGamingRental.Models
{
    public class User
    {
        public string UserId { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Role { get; set; } = "user";
    }

    public class Server
    {
        public string ServerId { get; set; } = string.Empty;
        public string ServerName { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;
        public int CpuTotal { get; set; }
        public int RamTotal { get; set; }
    }

    public class Vm
    {
        public string VmId { get; set; } = string.Empty;
        public string VmName { get; set; } = string.Empty;
        public string PackageId { get; set; } = string.Empty;
        public string PackageName { get; set; } = string.Empty; // Human-readable package name
        public string Status { get; set; } = string.Empty;
        public string ServerId { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;    // Human-readable server location
        public string CurrentUser { get; set; } = string.Empty; // User currently using this VM
    }

    public class Package
    {
        public string PackageId { get; set; } = string.Empty;
        public string PackageName { get; set; } = string.Empty;
        public decimal PackagePerHour { get; set; }
        public int MaxRam { get; set; }
        public string CpuName { get; set; } = string.Empty;
        public int StorageGb { get; set; }
        public string Gpu { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
    }

    public class Game
    {
        public string GameId { get; set; } = string.Empty;
        public string GameName { get; set; } = string.Empty;
        public string Genre { get; set; } = string.Empty;
        public string Developer { get; set; } = string.Empty;
        public bool IsSelected { get; set; } // UI helper for multi-select
    }

    public class GameInstall
    {
        public string InstallId { get; set; } = string.Empty;
        public string VmId { get; set; } = string.Empty;
        public string GameId { get; set; } = string.Empty;
    }

    public class Rental
    {
        public string RentalId { get; set; } = string.Empty;
        public string UserId { get; set; } = string.Empty;
        public decimal TotalPrice { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }

        // Joined properties for UI
        public string VmName { get; set; } = string.Empty;
        public string PackageName { get; set; } = string.Empty;
    }

    public class RentalDetail
    {
        public string DetailId { get; set; } = string.Empty;
        public string RentalId { get; set; } = string.Empty;
        public string VmId { get; set; } = string.Empty;
        public string PackageId { get; set; } = string.Empty;
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public decimal Subtotal { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    public class Payment
    {
        public string PaymentId { get; set; } = string.Empty;
        public string RentalId { get; set; } = string.Empty;
        public string PaymentMethod { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public DateTime PaymentDate { get; set; }
    }

    public class SupportTicket
    {
        public string TicketId { get; set; } = string.Empty;
        public string UserId { get; set; } = string.Empty;
        public string Issue { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedDate { get; set; }
        public string? AdminReply { get; set; }
    }

    // DTO for dashboard active VM display
    public class ActiveVmInfo
    {
        public string VmId { get; set; } = string.Empty;
        public string VmName { get; set; } = string.Empty;
        public string PackageName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public string TimeDisplay
        {
            get
            {
                if (StartTime > DateTime.Now)
                {
                    var startsIn = StartTime - DateTime.Now;
                    return $"Starts at {StartTime:MMM dd, HH:mm} (in {(int)startsIn.TotalHours}h {startsIn.Minutes}m)";
                }

                var remaining = EndTime - DateTime.Now;
                if (remaining.TotalSeconds <= 0) return "Expired";
                return $"Time Left: {(int)remaining.TotalHours}h {remaining.Minutes}m";
            }
        }
        public bool IsActive => EndTime > DateTime.Now && Status == "Active";
    }
}
