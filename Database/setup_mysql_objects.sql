-- ════════════════════════════════════════════════════════════════
--  VM Gaming Rental System - MySQL Objects Setup
--  VIEWs, STORED PROCEDUREs, TRIGGERs
--  Run this script in phpMyAdmin or MySQL Workbench
-- ════════════════════════════════════════════════════════════════

USE vmgamingsystem;

-- ═══════════════════ VIEWs ═══════════════════

-- VIEW 1: Active Rentals (used by user dashboard)
CREATE OR REPLACE VIEW v_active_rentals AS
SELECT rd.detail_id, rd.rental_id, rd.vm_id, v.vm_name,
       p.package_name, rd.status, rd.start_time, rd.end_time,
       r.user_id
FROM rental r
JOIN rental_detail rd ON r.rental_id = rd.rental_id
JOIN vm v ON rd.vm_id = v.vm_id
JOIN package p ON rd.package_id = p.package_id
WHERE rd.status IN ('Active','Pending','Provisioning');

-- VIEW 2: Rental History (used by profile/history page)
CREATE OR REPLACE VIEW v_rental_history AS
SELECT r.rental_id, r.user_id, r.total_price, r.status, r.created_at,
       COALESCE(v.vm_name, 'N/A') AS vm_name,
       COALESCE(p.package_name, 'N/A') AS package_name
FROM rental r
LEFT JOIN rental_detail rd ON r.rental_id = rd.rental_id
LEFT JOIN vm v ON rd.vm_id = v.vm_id
LEFT JOIN package p ON rd.package_id = p.package_id;

-- VIEW 3: VM Overview (used by admin panel)
CREATE OR REPLACE VIEW v_vm_overview AS
SELECT v.vm_id, v.vm_name, v.status, v.package_id, v.server_id,
       COALESCE(p.package_name, v.package_id, '—') AS package_name,
       COALESCE(s.location, v.server_id, '—') AS location
FROM vm v
LEFT JOIN package p ON v.package_id = p.package_id
LEFT JOIN server s ON v.server_id = s.server_id;


-- ═══════════════════ STORED PROCEDURE ═══════════════════

DROP PROCEDURE IF EXISTS sp_refresh_rental_statuses;

DELIMITER //
CREATE PROCEDURE sp_refresh_rental_statuses()
BEGIN
    -- 1. Expire overdue rental details
    UPDATE rental_detail
    SET status = 'Expired'
    WHERE status IN ('Active', 'Pending', 'Provisioning')
    AND end_time <= NOW();

    -- 2. Activate pending rentals that reached start time
    UPDATE rental_detail
    SET status = 'Active'
    WHERE status = 'Pending'
    AND start_time <= NOW() AND end_time > NOW();

    -- 3. Expire parent rentals with expired details
    UPDATE rental r
    JOIN rental_detail rd ON r.rental_id = rd.rental_id
    SET r.status = 'Expired'
    WHERE rd.status = 'Expired' AND r.status != 'Expired';

    -- 4. Activate parent rentals with active details
    UPDATE rental r
    JOIN rental_detail rd ON r.rental_id = rd.rental_id
    SET r.status = 'Active'
    WHERE rd.status = 'Active' AND r.status = 'Pending';

    -- 5. Release VMs with no remaining active rentals
    UPDATE vm
    SET status = 'Available'
    WHERE status = 'InUse'
    AND NOT EXISTS (
        SELECT 1 FROM rental_detail
        WHERE rental_detail.vm_id = vm.vm_id
        AND rental_detail.status IN ('Active','Pending','Provisioning')
    );
END //
DELIMITER ;


-- ═══════════════════ TRIGGERs ═══════════════════

-- TRIGGER 1: Auto-set VM to InUse when a new rental is created
DROP TRIGGER IF EXISTS trg_after_rental_detail_insert;

DELIMITER //
CREATE TRIGGER trg_after_rental_detail_insert
AFTER INSERT ON rental_detail
FOR EACH ROW
BEGIN
    IF NEW.status IN ('Active', 'Pending', 'Provisioning') THEN
        UPDATE vm SET status = 'InUse' WHERE vm_id = NEW.vm_id;
    END IF;
END //
DELIMITER ;

-- TRIGGER 2: Auto-release VM when rental expires (if no other active rentals)
DROP TRIGGER IF EXISTS trg_after_rental_detail_update;

DELIMITER //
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
END //
DELIMITER ;

-- ═══════════════════ STORED PROCEDURE with TRANSACTION ═══════════════════

DROP PROCEDURE IF EXISTS sp_create_rental;

DELIMITER //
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

    -- Error handler: ROLLBACK if anything fails
    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        SELECT FALSE AS success, 'Rental failed due to a database error.' AS message;
    END;

    -- Validate package exists
    SELECT package_per_hour INTO v_price FROM package WHERE package_id = p_package_id LIMIT 1;
    IF v_price IS NULL THEN
        SELECT FALSE AS success, 'Package not found.' AS message;
        LEAVE proc_body;
    END IF;

    SET v_subtotal = v_price * p_hours;

    -- Find available VM
    SELECT vm_id INTO v_vm_id FROM vm WHERE package_id = p_package_id AND status = 'Available' LIMIT 1;
    IF v_vm_id IS NULL THEN
        SELECT FALSE AS success, 'No VMs available for this package.' AS message;
        LEAVE proc_body;
    END IF;

    SET v_rental_id = UUID();
    SET v_detail_id = UUID();
    SET v_end_time = DATE_ADD(p_start_time, INTERVAL p_hours HOUR);
    SET v_status = IF(p_start_time > DATE_ADD(NOW(), INTERVAL 5 MINUTE), 'Pending', 'Active');

    -- ═══ START TRANSACTION ═══
    START TRANSACTION;

    INSERT INTO rental (rental_id, user_id, total_price, status, created_at)
    VALUES (v_rental_id, p_user_id, v_subtotal, v_status, NOW());

    INSERT INTO rental_detail (detail_id, rental_id, vm_id, package_id, start_time, end_time, subtotal, status)
    VALUES (v_detail_id, v_rental_id, v_vm_id, p_package_id, p_start_time, v_end_time, v_subtotal, v_status);

    INSERT INTO payment (payment_id, rental_id, payment_method, amount, payment_date)
    VALUES (UUID(), v_rental_id, p_payment_method, v_subtotal, NOW());

    -- Install games from comma-separated list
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
    -- ═══ END TRANSACTION ═══

    SELECT TRUE AS success, CONCAT('Rental created successfully! VM: ', v_vm_id) AS message;
END //
DELIMITER ;
