-- ═══════════════════════════════════════════════════════
--  VM Gaming Rental System — Database Setup Script
--  MySQL 8.0+ / MariaDB 10.5+
-- ═══════════════════════════════════════════════════════

CREATE DATABASE IF NOT EXISTS vmgamingsystem;
USE vmgamingsystem;

-- ─── Users ───
CREATE TABLE IF NOT EXISTS user (
    user_id VARCHAR(45) PRIMARY KEY,
    username VARCHAR(45) NOT NULL UNIQUE,
    password VARCHAR(255) NOT NULL,
    email VARCHAR(45) NOT NULL UNIQUE,
    phone VARCHAR(45)
);

-- ─── Servers ───
CREATE TABLE IF NOT EXISTS server (
    server_id VARCHAR(45) PRIMARY KEY,
    server_name VARCHAR(45),
    location VARCHAR(255),
    cpu_total INT(11),
    ram_total INT(11)
);

-- ─── Packages ───
CREATE TABLE IF NOT EXISTS package (
    package_id VARCHAR(45) PRIMARY KEY,
    package_name VARCHAR(45),
    package_per_hour DECIMAL(10,2),
    max_ram INT(11),
    cpu_name VARCHAR(25),
    storage_gb INT(15),
    gpu VARCHAR(25)
);

-- ─── VMs ───
CREATE TABLE IF NOT EXISTS vm (
    vm_id VARCHAR(45) PRIMARY KEY,
    vm_name VARCHAR(45),
    package_id VARCHAR(45),
    status VARCHAR(45) DEFAULT 'Available',
    server_id VARCHAR(45),
    FOREIGN KEY (package_id) REFERENCES package(package_id),
    FOREIGN KEY (server_id) REFERENCES server(server_id)
);

-- ─── Games ───
CREATE TABLE IF NOT EXISTS game (
    game_id VARCHAR(45) PRIMARY KEY,
    game_name VARCHAR(45),
    genre VARCHAR(45),
    developer VARCHAR(45)
);

-- ─── Game Installs ───
CREATE TABLE IF NOT EXISTS gameinstall (
    install_id VARCHAR(45) PRIMARY KEY,
    vm_id VARCHAR(45),
    game_id VARCHAR(45),
    FOREIGN KEY (vm_id) REFERENCES vm(vm_id),
    FOREIGN KEY (game_id) REFERENCES game(game_id)
);

-- ─── Rentals ───
CREATE TABLE IF NOT EXISTS rental (
    rental_id VARCHAR(45) PRIMARY KEY,
    user_id VARCHAR(45),
    total_price DECIMAL(10,2),
    status VARCHAR(45) DEFAULT 'Active',
    created_at DATETIME DEFAULT CURRENT_TIMESTAMP,
    FOREIGN KEY (user_id) REFERENCES user(user_id)
);

-- ─── Rental Details ───
CREATE TABLE IF NOT EXISTS rental_detail (
    detail_id VARCHAR(45) PRIMARY KEY,
    rental_id VARCHAR(45),
    vm_id VARCHAR(45),
    package_id VARCHAR(45),
    start_time DATETIME,
    end_time DATETIME,
    subtotal DECIMAL(10,2),
    status VARCHAR(45) DEFAULT 'Active',
    FOREIGN KEY (rental_id) REFERENCES rental(rental_id),
    FOREIGN KEY (vm_id) REFERENCES vm(vm_id),
    FOREIGN KEY (package_id) REFERENCES package(package_id)
);

-- ─── Payments ───
CREATE TABLE IF NOT EXISTS payment (
    payment_id VARCHAR(45) PRIMARY KEY,
    rental_id VARCHAR(45),
    payment_method VARCHAR(45),
    amount DECIMAL(10,2),
    payment_date TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    FOREIGN KEY (rental_id) REFERENCES rental(rental_id)
);

-- ─── Support Tickets ───
CREATE TABLE IF NOT EXISTS supportticket (
    ticket_id VARCHAR(45) PRIMARY KEY,
    user_id VARCHAR(45),
    issue VARCHAR(1000),
    status VARCHAR(45) DEFAULT 'Open',
    created_date TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    FOREIGN KEY (user_id) REFERENCES user(user_id)
);


-- ═══════════════════════════════════════════════════════
--  SAMPLE DATA (for testing)
-- ═══════════════════════════════════════════════════════

-- Servers
INSERT INTO server VALUES
('srv-001', 'US-East-Gaming-01', 'US East (Virginia)', 128, 512),
('srv-002', 'EU-West-Gaming-01', 'EU West (Frankfurt)', 96, 384);

-- Packages
INSERT INTO package VALUES
('pkg-basic',   'Basic',   2.50,  16, 'Intel i5-12400',  256, 'RTX 3060'),
('pkg-pro',     'Pro',     4.99,  32, 'Intel i7-13700K', 512, 'RTX 4070'),
('pkg-ultra',   'Ultra',   9.99,  64, 'Intel i9-14900K', 1024, 'RTX 4090'),
('pkg-starter', 'Starter', 1.50,   8, 'Intel i3-12100',  128, 'GTX 1660 Super');

-- VMs
INSERT INTO vm VALUES
('vm-001', 'GamingVM-Basic-01',   'pkg-basic',   'Available', 'srv-001'),
('vm-002', 'GamingVM-Basic-02',   'pkg-basic',   'Available', 'srv-001'),
('vm-003', 'GamingVM-Pro-01',     'pkg-pro',     'Available', 'srv-001'),
('vm-004', 'GamingVM-Pro-02',     'pkg-pro',     'Available', 'srv-002'),
('vm-005', 'GamingVM-Ultra-01',   'pkg-ultra',   'Available', 'srv-002'),
('vm-006', 'GamingVM-Starter-01', 'pkg-starter', 'Available', 'srv-001');

-- Games
INSERT INTO game VALUES
('game-001', 'Grand Theft Auto V',     'Action',    'Rockstar Games'),
('game-002', 'Cyberpunk 2077',         'RPG',       'CD Projekt Red'),
('game-003', 'Elden Ring',             'RPG',       'FromSoftware'),
('game-004', 'VALORANT',               'FPS',       'Riot Games'),
('game-005', 'Counter-Strike 2',       'FPS',       'Valve'),
('game-006', 'Fortnite',               'Battle Royale', 'Epic Games'),
('game-007', 'Apex Legends',           'Battle Royale', 'Respawn'),
('game-008', 'The Witcher 3',          'RPG',       'CD Projekt Red'),
('game-009', 'Minecraft',              'Sandbox',   'Mojang'),
('game-010', 'Red Dead Redemption 2',  'Action',    'Rockstar Games');

-- Test user (password: "test123" hashed with BCrypt)
-- You can register a new user through the app instead
INSERT INTO user VALUES
('usr-test', 'testuser', '$2a$12$LJ3m4ys3Lg4gGOL.Nf7YxOJNRQqjPxzOg4OxwZ9tDkGXHzPYzZKi', 'test@example.com', '0812345678');
