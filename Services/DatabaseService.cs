using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MySqlConnector;
using VMGamingRental.Models;

namespace VMGamingRental.Services
{
    public class DatabaseService
    {
        // ═══════════════════════════════════════════════════════════════
        //  UPDATE THIS CONNECTION STRING WITH YOUR MYSQL CREDENTIALS
        // ═══════════════════════════════════════════════════════════════
        private const string ConnectionString =
            "Server=localhost;Port=3306;Database=vmgamingsystem;User=root;Password=;";

        private static bool _dbObjectsInitialized = false;

        private async Task<MySqlConnection> GetConnectionAsync()
        {
            var conn = new MySqlConnection(ConnectionString);
            await conn.OpenAsync();
            if (!_dbObjectsInitialized)
            {
                await InitializeDatabaseObjectsAsync(conn);
                _dbObjectsInitialized = true;
            }
            return conn;
        }

        // Auto-migration: ensures required columns exist
        private static bool _schemaChecked = false;
        private async Task EnsureSchemaAsync(MySqlConnection conn)
        {
            if (_schemaChecked) return;
            try
            {
                // Add user_hidden column if it doesn't exist (for soft-delete)
                var cmd = new MySqlCommand(@"
                    SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS 
                    WHERE TABLE_SCHEMA = DATABASE() 
                    AND TABLE_NAME = 'supportticket' 
                    AND COLUMN_NAME = 'user_hidden'", conn);
                long exists = (long)(await cmd.ExecuteScalarAsync() ?? 0);
                if (exists == 0)
                {
                    var alterCmd = new MySqlCommand(
                        "ALTER TABLE supportticket ADD COLUMN user_hidden TINYINT(1) DEFAULT 0", conn);
                    await alterCmd.ExecuteNonQueryAsync();
                }
                _schemaChecked = true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Schema check error: {ex.Message}");
            }
        }

        // ──────────────── AUTO-CREATE VIEWs, PROCEDUREs, TRIGGERs ────────────────

        private async Task InitializeDatabaseObjectsAsync(MySqlConnection conn)
        {
            try
            {
                // ═══ VIEWs ═══
                await new MySqlCommand(@"
                    CREATE OR REPLACE VIEW v_active_rentals AS
                    SELECT rd.detail_id, rd.rental_id, rd.vm_id, v.vm_name,
                           p.package_name, rd.status, rd.start_time, rd.end_time, r.user_id
                    FROM rental r
                    JOIN rental_detail rd ON r.rental_id = rd.rental_id
                    JOIN vm v ON rd.vm_id = v.vm_id
                    JOIN package p ON rd.package_id = p.package_id
                    WHERE rd.status IN ('Active','Pending','Provisioning')", conn).ExecuteNonQueryAsync();

                await new MySqlCommand(@"
                    CREATE OR REPLACE VIEW v_rental_history AS
                    SELECT r.rental_id, r.user_id, r.total_price, r.status, r.created_at,
                           COALESCE(v.vm_name, 'N/A') AS vm_name,
                           COALESCE(p.package_name, 'N/A') AS package_name
                    FROM rental r
                    LEFT JOIN rental_detail rd ON r.rental_id = rd.rental_id
                    LEFT JOIN vm v ON rd.vm_id = v.vm_id
                    LEFT JOIN package p ON rd.package_id = p.package_id", conn).ExecuteNonQueryAsync();

                await new MySqlCommand(@"
                    CREATE OR REPLACE VIEW v_vm_overview AS
                    SELECT v.vm_id, v.vm_name, v.status, v.package_id, v.server_id,
                           COALESCE(p.package_name, v.package_id, '—') AS package_name,
                           COALESCE(s.location, v.server_id, '—') AS location
                    FROM vm v
                    LEFT JOIN package p ON v.package_id = p.package_id
                    LEFT JOIN server s ON v.server_id = s.server_id", conn).ExecuteNonQueryAsync();

                // ═══ STORED PROCEDURE ═══
                await new MySqlCommand("DROP PROCEDURE IF EXISTS sp_refresh_rental_statuses", conn).ExecuteNonQueryAsync();
                await new MySqlCommand(@"
                    CREATE PROCEDURE sp_refresh_rental_statuses()
                    BEGIN
                        UPDATE rental_detail SET status = 'Expired'
                        WHERE status IN ('Active','Pending','Provisioning') AND end_time <= NOW();

                        UPDATE rental_detail SET status = 'Active'
                        WHERE status = 'Pending' AND start_time <= NOW() AND end_time > NOW();

                        UPDATE rental r JOIN rental_detail rd ON r.rental_id = rd.rental_id
                        SET r.status = 'Expired'
                        WHERE rd.status = 'Expired' AND r.status != 'Expired';

                        UPDATE rental r JOIN rental_detail rd ON r.rental_id = rd.rental_id
                        SET r.status = 'Active'
                        WHERE rd.status = 'Active' AND r.status = 'Pending';

                        UPDATE vm SET status = 'Available'
                        WHERE status = 'InUse'
                        AND NOT EXISTS (
                            SELECT 1 FROM rental_detail
                            WHERE rental_detail.vm_id = vm.vm_id
                            AND rental_detail.status IN ('Active','Pending','Provisioning')
                        );
                    END", conn).ExecuteNonQueryAsync();

                // ═══ TRIGGERs ═══
                await new MySqlCommand("DROP TRIGGER IF EXISTS trg_after_rental_detail_insert", conn).ExecuteNonQueryAsync();
                await new MySqlCommand(@"
                    CREATE TRIGGER trg_after_rental_detail_insert
                    AFTER INSERT ON rental_detail
                    FOR EACH ROW
                    BEGIN
                        IF NEW.status IN ('Active','Pending','Provisioning') THEN
                            UPDATE vm SET status = 'InUse' WHERE vm_id = NEW.vm_id;
                        END IF;
                    END", conn).ExecuteNonQueryAsync();

                await new MySqlCommand("DROP TRIGGER IF EXISTS trg_after_rental_detail_update", conn).ExecuteNonQueryAsync();
                await new MySqlCommand(@"
                    CREATE TRIGGER trg_after_rental_detail_update
                    AFTER UPDATE ON rental_detail
                    FOR EACH ROW
                    BEGIN
                        IF NEW.status = 'Expired' AND OLD.status != 'Expired' THEN
                            IF NOT EXISTS (
                                SELECT 1 FROM rental_detail
                                WHERE vm_id = NEW.vm_id
                                AND status IN ('Active','Pending','Provisioning')
                                AND detail_id != NEW.detail_id
                            ) THEN
                                UPDATE vm SET status = 'Available' WHERE vm_id = NEW.vm_id;
                            END IF;
                        END IF;
                    END", conn).ExecuteNonQueryAsync();

                // ═══ STORED PROCEDURE: sp_create_rental (with TRANSACTION inside) ═══
                await new MySqlCommand("DROP PROCEDURE IF EXISTS sp_create_rental", conn).ExecuteNonQueryAsync();
                await new MySqlCommand(@"
                    CREATE PROCEDURE sp_create_rental(
                        IN p_user_id VARCHAR(255),
                        IN p_package_id VARCHAR(255),
                        IN p_hours INT,
                        IN p_payment_method VARCHAR(100),
                        IN p_start_time DATETIME,
                        IN p_game_ids TEXT
                    )
                    proc_body: BEGIN
                        DECLARE v_price DECIMAL(10,2);
                        DECLARE v_subtotal DECIMAL(10,2);
                        DECLARE v_vm_id VARCHAR(255);
                        DECLARE v_rental_id VARCHAR(255);
                        DECLARE v_detail_id VARCHAR(255);
                        DECLARE v_end_time DATETIME;
                        DECLARE v_status VARCHAR(20);
                        DECLARE v_game_id VARCHAR(255);
                        DECLARE v_game_count INT DEFAULT 0;
                        DECLARE v_i INT DEFAULT 1;

                        DECLARE EXIT HANDLER FOR SQLEXCEPTION
                        BEGIN
                            ROLLBACK;
                            SELECT FALSE AS success, 'Rental failed due to a database error.' AS message;
                        END;

                        SELECT package_per_hour INTO v_price FROM package WHERE package_id = p_package_id LIMIT 1;
                        IF v_price IS NULL THEN
                            SELECT FALSE AS success, 'Package not found.' AS message;
                            LEAVE proc_body;
                        END IF;

                        SET v_subtotal = v_price * p_hours;

                        SELECT vm_id INTO v_vm_id FROM vm WHERE package_id = p_package_id AND status = 'Available' LIMIT 1;
                        IF v_vm_id IS NULL THEN
                            SELECT FALSE AS success, 'No VMs available for this package. Please try again later.' AS message;
                            LEAVE proc_body;
                        END IF;

                        SET v_rental_id = UUID();
                        SET v_detail_id = UUID();
                        SET v_end_time = DATE_ADD(p_start_time, INTERVAL p_hours HOUR);
                        SET v_status = IF(p_start_time > DATE_ADD(NOW(), INTERVAL 5 MINUTE), 'Pending', 'Active');

                        START TRANSACTION;

                        INSERT INTO rental (rental_id, user_id, total_price, status, created_at)
                        VALUES (v_rental_id, p_user_id, v_subtotal, v_status, NOW());

                        INSERT INTO rental_detail (detail_id, rental_id, vm_id, package_id, start_time, end_time, subtotal, status)
                        VALUES (v_detail_id, v_rental_id, v_vm_id, p_package_id, p_start_time, v_end_time, v_subtotal, v_status);

                        INSERT INTO payment (payment_id, rental_id, payment_method, amount, payment_date)
                        VALUES (UUID(), v_rental_id, p_payment_method, v_subtotal, NOW());

                        IF p_game_ids IS NOT NULL AND LENGTH(p_game_ids) > 0 THEN
                            SET v_game_count = LENGTH(p_game_ids) - LENGTH(REPLACE(p_game_ids, ',', '')) + 1;
                            SET v_i = 1;
                            WHILE v_i <= v_game_count DO
                                SET v_game_id = TRIM(SUBSTRING_INDEX(SUBSTRING_INDEX(p_game_ids, ',', v_i), ',', -1));
                                IF LENGTH(v_game_id) > 0 THEN
                                    INSERT INTO gameinstall (install_id, vm_id, game_id)
                                    VALUES (UUID(), v_vm_id, v_game_id);
                                END IF;
                                SET v_i = v_i + 1;
                            END WHILE;
                        END IF;

                        COMMIT;

                        SELECT TRUE AS success, CONCAT('Rental created successfully! VM: ', v_vm_id) AS message;
                    END", conn).ExecuteNonQueryAsync();

                System.Diagnostics.Debug.WriteLine("Database VIEWs, PROCEDUREs, and TRIGGERs initialized.");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"DB Objects Init Error: {ex.Message}");
            }
        }

        // ──────────────────── AUTHENTICATION ────────────────────

        public async Task<User?> AuthenticateUser(string username, string password)
        {
            await using var conn = await GetConnectionAsync();
            var cmd = new MySqlCommand(
                "SELECT user_id, username, password, email, phone, role FROM user WHERE username = @u OR email = @u",
                conn);
            cmd.Parameters.AddWithValue("@u", username);

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                string storedHash = reader.GetString("password");
                if (BCrypt.Net.BCrypt.Verify(password, storedHash))
                {
                    return new User
                    {
                        UserId = reader.GetString("user_id"),
                        Username = reader.GetString("username"),
                        Email = reader.GetString("email"),
                        Phone = reader.GetString("phone"),
                        Role = reader.GetString("role")
                    };
                }
            }
            return null;
        }

        public async Task<(bool Success, string Message)> RegisterUser(string username, string email, string phone, string password)
        {
            try
            {
                await using var conn = await GetConnectionAsync();

                // Check if username or email already exists
                var checkCmd = new MySqlCommand(
                    "SELECT COUNT(*) FROM user WHERE username = @u OR email = @e", conn);
                checkCmd.Parameters.AddWithValue("@u", username);
                checkCmd.Parameters.AddWithValue("@e", email);
                long count = (long)(await checkCmd.ExecuteScalarAsync() ?? 0);
                if (count > 0)
                    return (false, "Username or email already exists.");

                // Hash password with BCrypt
                string hashedPassword = BCrypt.Net.BCrypt.HashPassword(password, workFactor: 12);

                var insertCmd = new MySqlCommand(
                    "INSERT INTO user (user_id, username, password, email, phone) VALUES (@id, @u, @p, @e, @ph)",
                    conn);
                insertCmd.Parameters.AddWithValue("@id", Guid.NewGuid().ToString());
                insertCmd.Parameters.AddWithValue("@u", username);
                insertCmd.Parameters.AddWithValue("@p", hashedPassword);
                insertCmd.Parameters.AddWithValue("@e", email);
                insertCmd.Parameters.AddWithValue("@ph", phone);

                await insertCmd.ExecuteNonQueryAsync();
                return (true, "Registration successful!");
            }
            catch (Exception ex)
            {
                return (false, $"Registration failed: {ex.Message}");
            }
        }

        // ──────────────────── PACKAGES ────────────────────

        public async Task<List<Package>> GetPackages()
        {
            var packages = new List<Package>();
            await using var conn = await GetConnectionAsync();
            var cmd = new MySqlCommand("SELECT * FROM package ORDER BY package_per_hour ASC", conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                packages.Add(new Package
                {
                    PackageId = reader.GetString("package_id"),
                    PackageName = reader.GetString("package_name"),
                    PackagePerHour = reader.GetDecimal("package_per_hour"),
                    MaxRam = reader.GetInt32("max_ram"),
                    CpuName = reader.GetString("cpu_name"),
                    StorageGb = reader.GetInt32("storage_gb"),
                    Gpu = reader.GetString("gpu"),
                    ImagePath = reader.GetString("package_id") switch 
                    {
                        "pkg-starter" => "pack://application:,,,/Assets/Images/starter.png",
                        "pkg-basic" => "pack://application:,,,/Assets/Images/basic.png",
                        "pkg-pro" => "pack://application:,,,/Assets/Images/pro.png",
                        "pkg-ultra" => "pack://application:,,,/Assets/Images/ultra.png",
                        _ => "pack://application:,,,/Assets/Images/basic.png"
                    }
                });
            }
            return packages;
        }

        // ──────────────────── GAMES ────────────────────

        public async Task<List<Game>> GetGames()
        {
            var games = new List<Game>();
            await using var conn = await GetConnectionAsync();
            var cmd = new MySqlCommand("SELECT * FROM game", conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                games.Add(new Game
                {
                    GameId = reader.GetString("game_id"),
                    GameName = reader.GetString("game_name"),
                    Genre = reader.GetString("genre"),
                    Developer = reader.GetString("developer")
                });
            }
            return games;
        }

        // ──────────────────── ACTIVE VMs ────────────────────
        // ──────────── Uses STORED PROCEDURE: sp_refresh_rental_statuses ────────────
        private async Task RefreshRentalStatuses(MySqlConnection conn)
        {
            try
            {
                var cmd = new MySqlCommand("CALL sp_refresh_rental_statuses()", conn);
                await cmd.ExecuteNonQueryAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"RefreshRentalStatuses Error: {ex.Message}");
            }
        }
        public async Task<List<ActiveVmInfo>> GetActiveVMs(string userId)
        {
            var vms = new List<ActiveVmInfo>();
            await using var conn = await GetConnectionAsync();
            
            // Clean up any expired rentals first
            await RefreshRentalStatuses(conn);

            // Uses VIEW: v_active_rentals
            var cmd = new MySqlCommand(@"
                SELECT rental_id, vm_id, vm_name, package_name, status, start_time, end_time
                FROM v_active_rentals
                WHERE user_id = @uid
                ORDER BY start_time DESC", conn);
            cmd.Parameters.AddWithValue("@uid", userId);
            
            await using (var reader = await cmd.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    vms.Add(new ActiveVmInfo
                    {
                        VmId = reader.GetString("vm_id"),
                        VmName = reader.GetString("vm_name"),
                        PackageName = reader.GetString("package_name"),
                        Status = reader.GetString("status"),
                        StartTime = reader.GetDateTime("start_time"),
                        EndTime = reader.GetDateTime("end_time")
                    });
                }
            }

            return vms;
        }

        // ──────────────────── CREATE RENTAL ────────────────────
        // Uses STORED PROCEDURE with TRANSACTION: sp_create_rental

        public async Task<(bool Success, string Message)> CreateRental(
            string userId, string packageId, int hours, List<string> gameIds, string paymentMethod, DateTime startTime)
        {
            try
            {
                await using var conn = await GetConnectionAsync();

                // ═══ CALL STORED PROCEDURE (TRANSACTION is inside the procedure) ═══
                var cmd = new MySqlCommand("CALL sp_create_rental(@uid, @pid, @hrs, @pm, @st, @gids)", conn);
                cmd.Parameters.AddWithValue("@uid", userId);
                cmd.Parameters.AddWithValue("@pid", packageId);
                cmd.Parameters.AddWithValue("@hrs", hours);
                cmd.Parameters.AddWithValue("@pm", paymentMethod);
                cmd.Parameters.AddWithValue("@st", startTime);
                cmd.Parameters.AddWithValue("@gids", string.Join(",", gameIds));

                await using var reader = await cmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    bool success = reader.GetBoolean("success");
                    string message = reader.GetString("message");
                    return (success, message);
                }
                return (false, "No response from database procedure.");
            }
            catch (Exception ex)
            {
                return (false, $"Rental failed: {ex.Message}");
            }
        }

        // ──────────────────── RENTAL HISTORY ────────────────────

        public async Task<List<Rental>> GetRentalHistory(string userId)
        {
            var rentals = new List<Rental>();
            await using var conn = await GetConnectionAsync();

            // Refresh statuses before fetching history
            await RefreshRentalStatuses(conn);

            // Uses VIEW: v_rental_history
            var cmd = new MySqlCommand(@"
                SELECT rental_id, user_id, total_price, status, created_at, vm_name, package_name
                FROM v_rental_history
                WHERE user_id = @uid 
                ORDER BY created_at DESC", conn);
            cmd.Parameters.AddWithValue("@uid", userId);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                rentals.Add(new Rental
                {
                    RentalId = reader.GetString("rental_id"),
                    UserId = reader.GetString("user_id"),
                    TotalPrice = reader.GetDecimal("total_price"),
                    Status = reader.GetString("status"),
                    CreatedAt = reader.GetDateTime("created_at"),
                    VmName = reader.IsDBNull(reader.GetOrdinal("vm_name")) ? "N/A" : reader.GetString("vm_name"),
                    PackageName = reader.IsDBNull(reader.GetOrdinal("package_name")) ? "N/A" : reader.GetString("package_name")
                });
            }
            return rentals;
        }

        // ──────────────────── PAYMENT HISTORY ────────────────────

        public async Task<List<Payment>> GetPaymentHistory(string userId)
        {
            var payments = new List<Payment>();
            await using var conn = await GetConnectionAsync();
            var cmd = new MySqlCommand(@"
                SELECT p.* FROM payment p
                JOIN rental r ON p.rental_id = r.rental_id
                WHERE r.user_id = @uid
                ORDER BY p.payment_date DESC", conn);
            cmd.Parameters.AddWithValue("@uid", userId);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                payments.Add(new Payment
                {
                    PaymentId = reader.GetString("payment_id"),
                    RentalId = reader.GetString("rental_id"),
                    PaymentMethod = reader.GetString("payment_method"),
                    Amount = reader.GetDecimal("amount"),
                    PaymentDate = reader.GetDateTime("payment_date")
                });
            }
            return payments;
        }

        // ──────────────────── SUPPORT TICKETS ────────────────────

        public async Task<(bool Success, string Message)> CreateTicket(string userId, string issue)
        {
            try
            {
                await using var conn = await GetConnectionAsync();
                var cmd = new MySqlCommand(
                    "INSERT INTO supportticket (ticket_id, user_id, issue, status, created_date) VALUES (@tid, @uid, @iss, 'Pending', @cd)",
                    conn);
                cmd.Parameters.AddWithValue("@tid", Guid.NewGuid().ToString());
                cmd.Parameters.AddWithValue("@uid", userId);
                cmd.Parameters.AddWithValue("@iss", issue);
                cmd.Parameters.AddWithValue("@cd", DateTime.Now);
                await cmd.ExecuteNonQueryAsync();
                return (true, "Ticket submitted successfully!");
            }
            catch (Exception ex)
            {
                return (false, $"Failed to submit ticket: {ex.Message}");
            }
        }

        public async Task<List<SupportTicket>> GetTickets(string userId)
        {
            var tickets = new List<SupportTicket>();
            await using var conn = await GetConnectionAsync();
            await EnsureSchemaAsync(conn);
            var cmd = new MySqlCommand(
                @"SELECT t.ticket_id, t.user_id, t.issue, t.status, t.created_date, t.admin_reply, u.username
                  FROM supportticket t
                  LEFT JOIN user u ON t.user_id = u.user_id
                  WHERE t.user_id = @uid AND (t.user_hidden IS NULL OR t.user_hidden = 0)
                  ORDER BY t.created_date DESC", conn);
            cmd.Parameters.AddWithValue("@uid", userId);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                tickets.Add(new SupportTicket {
                    TicketId = reader.GetString("ticket_id"),
                    UserId = reader.IsDBNull(reader.GetOrdinal("username")) ? reader.GetString("user_id") : reader.GetString("username"),
                    Issue = reader.GetString("issue"),
                    Status = reader.GetString("status"),
                    CreatedDate = reader.GetDateTime("created_date"),
                    AdminReply = reader.IsDBNull(reader.GetOrdinal("admin_reply")) ? null : reader.GetString("admin_reply")
                });
            }
            return tickets;
        }

        public async Task DeleteTicket(string ticketId, string userId)
        {
            await using var conn = await GetConnectionAsync();
            await EnsureSchemaAsync(conn);
            // Soft-delete: hide from user but keep in database for admin
            var cmd = new MySqlCommand(
                "UPDATE supportticket SET user_hidden = 1 WHERE ticket_id = @tid AND user_id = @uid", conn);
            cmd.Parameters.AddWithValue("@tid", ticketId);
            cmd.Parameters.AddWithValue("@uid", userId);
            await cmd.ExecuteNonQueryAsync();
        }

        // ──────────────────── RESET PASSWORD ────────────────────

        public async Task<(bool Success, string Message)> ResetPassword(string username, string email, string phone, string newPassword)
        {
            try
            {
                await using var conn = await GetConnectionAsync();

                // Verify identity by matching username + email + phone
                var checkCmd = new MySqlCommand(
                    "SELECT user_id FROM user WHERE username = @u AND email = @e AND phone = @ph", conn);
                checkCmd.Parameters.AddWithValue("@u", username);
                checkCmd.Parameters.AddWithValue("@e", email);
                checkCmd.Parameters.AddWithValue("@ph", phone);

                var result = await checkCmd.ExecuteScalarAsync();
                if (result == null)
                    return (false, "No account found matching those details. Please check your username, email, and phone.");

                // Hash the new password
                string hashedPassword = BCrypt.Net.BCrypt.HashPassword(newPassword, workFactor: 12);

                var updateCmd = new MySqlCommand(
                    "UPDATE user SET password = @p WHERE user_id = @uid", conn);
                updateCmd.Parameters.AddWithValue("@p", hashedPassword);
                updateCmd.Parameters.AddWithValue("@uid", result.ToString());
                await updateCmd.ExecuteNonQueryAsync();

                return (true, "Password reset successfully! You can now sign in with your new password.");
            }
            catch (Exception ex)
            {
                return (false, $"Reset failed: {ex.Message}");
            }
        }

        // ──────────────────── CHANGE PASSWORD (from Profile) ────────────────────

        public async Task<(bool Success, string Message)> ChangePasswordFromProfile(string userId, string currentPassword, string newPassword)
        {
            try
            {
                await using var conn = await GetConnectionAsync();

                // Verify current password
                var checkCmd = new MySqlCommand("SELECT password FROM user WHERE user_id = @uid", conn);
                checkCmd.Parameters.AddWithValue("@uid", userId);
                var storedHash = await checkCmd.ExecuteScalarAsync();
                if (storedHash == null)
                    return (false, "User not found.");

                if (!BCrypt.Net.BCrypt.Verify(currentPassword, storedHash.ToString()!))
                    return (false, "Current password is incorrect.");

                if (newPassword.Length < 6)
                    return (false, "New password must be at least 6 characters.");

                // Hash and save new password
                string hashedNew = BCrypt.Net.BCrypt.HashPassword(newPassword, workFactor: 12);
                var updateCmd = new MySqlCommand("UPDATE user SET password = @p WHERE user_id = @uid", conn);
                updateCmd.Parameters.AddWithValue("@p", hashedNew);
                updateCmd.Parameters.AddWithValue("@uid", userId);
                await updateCmd.ExecuteNonQueryAsync();

                return (true, "Password changed successfully!");
            }
            catch (Exception ex)
            {
                return (false, $"Error: {ex.Message}");
            }
        }

        // ──────────────────── ADMIN USER MANAGEMENT ────────────────────

        public async Task<List<User>> GetAllUsers()
        {
            var users = new List<User>();
            await using var conn = await GetConnectionAsync();
            var cmd = new MySqlCommand("SELECT user_id, username, email, phone, role FROM user ORDER BY role ASC, username ASC", conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                users.Add(new User
                {
                    UserId = reader["user_id"]?.ToString() ?? "",
                    Username = reader["username"]?.ToString() ?? "",
                    Email = reader["email"]?.ToString() ?? "",
                    Phone = reader["phone"]?.ToString() ?? "",
                    Role = reader["role"]?.ToString() ?? "user"
                });
            }
            return users;
        }

        public async Task<(bool Success, string Message)> AdminUpdateUser(string userId, string email, string phone, string role)
        {
            try
            {
                await using var conn = await GetConnectionAsync();
                var cmd = new MySqlCommand(
                    "UPDATE user SET email = @e, phone = @ph, role = @r WHERE user_id = @uid", conn);
                cmd.Parameters.AddWithValue("@e", email);
                cmd.Parameters.AddWithValue("@ph", phone);
                cmd.Parameters.AddWithValue("@r", role);
                cmd.Parameters.AddWithValue("@uid", userId);
                await cmd.ExecuteNonQueryAsync();
                return (true, "User updated successfully!");
            }
            catch (Exception ex)
            {
                return (false, $"Update failed: {ex.Message}");
            }
        }

        public async Task<(bool Success, string Message)> AdminResetUserPassword(string userId, string newPassword)
        {
            try
            {
                await using var conn = await GetConnectionAsync();
                string hashed = BCrypt.Net.BCrypt.HashPassword(newPassword, workFactor: 12);
                var cmd = new MySqlCommand("UPDATE user SET password = @p WHERE user_id = @uid", conn);
                cmd.Parameters.AddWithValue("@p", hashed);
                cmd.Parameters.AddWithValue("@uid", userId);
                await cmd.ExecuteNonQueryAsync();
                return (true, "Password has been reset!");
            }
            catch (Exception ex)
            {
                return (false, $"Reset failed: {ex.Message}");
            }
        }

        // ──────────────────── ADMIN QUERIES ────────────────────

        public async Task<int> GetTotalUserCount()
        {
            await using var conn = await GetConnectionAsync();
            var cmd = new MySqlCommand("SELECT COUNT(*) FROM user WHERE role = 'user'", conn);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }

        public async Task<int> GetActiveVMCount()
        {
            await using var conn = await GetConnectionAsync();
            await RefreshRentalStatuses(conn); // Sync expiration before counting
            var cmd = new MySqlCommand("SELECT COUNT(*) FROM rental_detail WHERE status IN ('Active', 'Pending', 'Provisioning')", conn);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }

        public async Task<int> GetPendingTicketCount()
        {
            await using var conn = await GetConnectionAsync();
            var cmd = new MySqlCommand("SELECT COUNT(*) FROM supportticket WHERE status = 'Pending' OR status = 'Open'", conn);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }

        public async Task<List<SupportTicket>> GetAllTickets()
        {
            var tickets = new List<SupportTicket>();
            await using var conn = await GetConnectionAsync();
            var cmd = new MySqlCommand(
                @"SELECT t.ticket_id, t.user_id, t.issue, t.status, t.created_date, t.admin_reply, u.username 
                  FROM supportticket t 
                  LEFT JOIN user u ON t.user_id = u.user_id 
                  ORDER BY t.created_date DESC", conn);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                tickets.Add(new SupportTicket
                {
                    TicketId = reader.GetString("ticket_id"),
                    UserId = reader.GetString("username"),
                    Issue = reader.GetString("issue"),
                    Status = reader.GetString("status"),
                    CreatedDate = reader.GetDateTime("created_date"),
                    AdminReply = reader.IsDBNull(reader.GetOrdinal("admin_reply")) ? null : reader.GetString("admin_reply")
                });
            }
            return tickets;
        }

        public async Task UpdateTicketStatus(string ticketId, string newStatus)
        {
            await using var conn = await GetConnectionAsync();
            var cmd = new MySqlCommand("UPDATE supportticket SET status = @s WHERE ticket_id = @id", conn);
            cmd.Parameters.AddWithValue("@s", newStatus);
            cmd.Parameters.AddWithValue("@id", ticketId);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task ResolveTicketWithReply(string ticketId, string reply)
        {
            await using var conn = await GetConnectionAsync();
            var cmd = new MySqlCommand("UPDATE supportticket SET status = 'Resolved', admin_reply = @reply WHERE ticket_id = @id", conn);
            cmd.Parameters.AddWithValue("@reply", reply);
            cmd.Parameters.AddWithValue("@id", ticketId);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task UpdateVMStatus(string vmId, string newStatus)
        {
            await using var conn = await GetConnectionAsync();
            
            // 1. Update the VM status
            var cmd = new MySqlCommand("UPDATE vm SET status = @s WHERE vm_id = @id", conn);
            cmd.Parameters.AddWithValue("@s", newStatus);
            cmd.Parameters.AddWithValue("@id", vmId);
            await cmd.ExecuteNonQueryAsync();

            // 2. If the admin manually sets a VM to 'Available', 'Maintenance', or 'Offline', 
            // we must also end any active rentals for that VM so the user dashboard stays in sync.
            if (newStatus != "InUse")
            {
                var terminateRentalsCmd = new MySqlCommand(@"
                    UPDATE rental_detail rd
                    INNER JOIN rental r ON rd.rental_id = r.rental_id
                    SET rd.status = 'Expired', r.status = 'Expired'
                    WHERE rd.vm_id = @vid AND rd.status IN ('Active','Pending','Provisioning');
                ", conn);
                terminateRentalsCmd.Parameters.AddWithValue("@vid", vmId);
                await terminateRentalsCmd.ExecuteNonQueryAsync();
            }
        }

        public async Task<List<Vm>> GetAllVMs()
        {
            var vms = new List<Vm>();
            try
            {
                await using var conn = await GetConnectionAsync();
                await RefreshRentalStatuses(conn);

                // Step 1: Uses VIEW: v_vm_overview
                var cmd = new MySqlCommand(
                    @"SELECT vm_id, vm_name, status, package_id, server_id, package_name, location
                      FROM v_vm_overview
                      ORDER BY vm_name ASC", conn);

                await using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    vms.Add(new Vm
                    {
                        VmId      = reader["vm_id"]?.ToString()  ?? "",
                        VmName    = reader["vm_name"]?.ToString() ?? "Unknown",
                        Status    = reader["status"]?.ToString()  ?? "Available",
                        PackageId = reader["package_id"]?.ToString() ?? "",
                        PackageName = reader["package_name"]?.ToString() ?? "—",
                        ServerId  = reader["server_id"]?.ToString() ?? "",
                        Location  = reader["location"]?.ToString() ?? "—",
                        CurrentUser = "—"
                    });
                }
                reader.Close();

                // Step 2: Find current users for InUse VMs (separate query to avoid GROUP BY issues)
                var userCmd = new MySqlCommand(
                    @"SELECT rd.vm_id, u.username, rd.status
                      FROM rental_detail rd
                      JOIN rental r ON rd.rental_id = r.rental_id
                      JOIN user u ON r.user_id = u.user_id
                      WHERE rd.status IN ('Active','Pending','Provisioning')", conn);
                await using var userReader = await userCmd.ExecuteReaderAsync();
                var vmUserMap = new Dictionary<string, (string username, string status)>();
                while (await userReader.ReadAsync())
                {
                    string vmId = userReader["vm_id"]?.ToString() ?? "";
                    string username = userReader["username"]?.ToString() ?? "—";
                    string rStatus = userReader["status"]?.ToString() ?? "Active";
                    vmUserMap[vmId] = (username, rStatus);
                }
                userReader.Close();

                // Step 3: Merge user data into the VM list
                foreach (var vm in vms)
                {
                    if (vmUserMap.TryGetValue(vm.VmId, out var data))
                    {
                        vm.CurrentUser = data.username;
                        // Show Pending if the rental hasn't started yet, else InUse
                        vm.Status = data.status == "Pending" ? "Pending" : "InUse";
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"GetAllVMs Error: {ex.Message}\n{ex.StackTrace}");
            }
            return vms;
        }
    }
}
