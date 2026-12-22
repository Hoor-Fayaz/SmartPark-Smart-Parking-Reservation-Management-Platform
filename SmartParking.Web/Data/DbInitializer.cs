using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;

namespace SmartParking.Web.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        await context.Database.MigrateAsync();

        // 1. Seed Roles
        foreach (var role in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        // 2. Seed Demo Users
        var adminUser = await EnsureUserAsync(userManager, "admin@smartparking.local", "Admin@123", "Super Administrator", AppRoles.SuperAdmin);
        var managerUser = await EnsureUserAsync(userManager, "manager@smartparking.local", "Manager@123", "Facility Manager", AppRoles.Manager);
        var operatorUser = await EnsureUserAsync(userManager, "operator@smartparking.local", "Operator@123", "Gate Operator", AppRoles.Operator);
        var customerUser = await EnsureUserAsync(userManager, "customer@smartparking.local", "Customer@123", "Hoor Fayaz", AppRoles.Customer);

        // 3. Seed Facilities, Zones, Spaces, and Pricing Rules
        if (!await context.ParkingFacilities.AnyAsync())
        {
            var comsatsFacility = new ParkingFacility
            {
                Name = "COMSATS Main Plaza Parking",
                Address = "University Road, Tobe Camp",
                City = "Abbottabad",
                OperatingHours = "24/7",
                TurnaroundMinutes = 0,
                Latitude = 34.1986,
                Longitude = 73.2435,
                IsActive = true
            };

            var cityCenterFacility = new ParkingFacility
            {
                Name = "City Center Commercial Garage",
                Address = "Mansehra Road, Jinnahabad",
                City = "Abbottabad",
                OperatingHours = "06:00 - 23:00",
                TurnaroundMinutes = 10,
                Latitude = 34.1795,
                Longitude = 73.2268,
                IsActive = true
            };

            var ayubFacility = new ParkingFacility
            {
                Name = "Ayub Medical Complex Smart Lot",
                Address = "Mandian, Mansehra Road",
                City = "Abbottabad",
                OperatingHours = "24/7",
                TurnaroundMinutes = 5,
                Latitude = 34.2054,
                Longitude = 73.2498,
                IsActive = true
            };

            context.ParkingFacilities.AddRange(comsatsFacility, cityCenterFacility, ayubFacility);
            await context.SaveChangesAsync();

            var zoneA = new ParkingZone { FacilityId = comsatsFacility.FacilityId, ZoneName = "Zone A - Ground Floor", Description = "Standard Cars & SUVs" };
            var zoneB = new ParkingZone { FacilityId = comsatsFacility.FacilityId, ZoneName = "Zone B - EV & Motorcycles", Description = "EV Charging & Two-Wheelers" };
            var zoneC = new ParkingZone { FacilityId = cityCenterFacility.FacilityId, ZoneName = "Level 1 - Covered", Description = "Covered commercial parking" };
            var zoneD = new ParkingZone { FacilityId = ayubFacility.FacilityId, ZoneName = "Visitor Lot - Main Gate", Description = "Hospital visitor & staff bays" };

            context.ParkingZones.AddRange(zoneA, zoneB, zoneC, zoneD);
            await context.SaveChangesAsync();

            var spaces = new List<ParkingSpace>
            {
                new() { ZoneId = zoneA.ZoneId, SpaceCode = "A-101", VehicleType = VehicleType.Car, SpaceStatus = SpaceStatus.Active },
                new() { ZoneId = zoneA.ZoneId, SpaceCode = "A-102", VehicleType = VehicleType.Car, SpaceStatus = SpaceStatus.Active },
                new() { ZoneId = zoneA.ZoneId, SpaceCode = "A-103", VehicleType = VehicleType.Car, SpaceStatus = SpaceStatus.Active },
                new() { ZoneId = zoneA.ZoneId, SpaceCode = "A-104", VehicleType = VehicleType.SUV, SpaceStatus = SpaceStatus.Active },
                new() { ZoneId = zoneA.ZoneId, SpaceCode = "A-105", VehicleType = VehicleType.Van, SpaceStatus = SpaceStatus.Active },
                new() { ZoneId = zoneB.ZoneId, SpaceCode = "B-201", VehicleType = VehicleType.EV, SpaceStatus = SpaceStatus.Active },
                new() { ZoneId = zoneB.ZoneId, SpaceCode = "B-202", VehicleType = VehicleType.Motorcycle, SpaceStatus = SpaceStatus.Active },
                new() { ZoneId = zoneB.ZoneId, SpaceCode = "B-203", VehicleType = VehicleType.Motorcycle, SpaceStatus = SpaceStatus.Active },
                new() { ZoneId = zoneC.ZoneId, SpaceCode = "C-101", VehicleType = VehicleType.Car, SpaceStatus = SpaceStatus.Active },
                new() { ZoneId = zoneC.ZoneId, SpaceCode = "C-102", VehicleType = VehicleType.Car, SpaceStatus = SpaceStatus.Active },
                new() { ZoneId = zoneC.ZoneId, SpaceCode = "C-103", VehicleType = VehicleType.SUV, SpaceStatus = SpaceStatus.Active },
                new() { ZoneId = zoneC.ZoneId, SpaceCode = "C-104", VehicleType = VehicleType.EV, SpaceStatus = SpaceStatus.Active },
                new() { ZoneId = zoneD.ZoneId, SpaceCode = "D-101", VehicleType = VehicleType.Car, SpaceStatus = SpaceStatus.Active },
                new() { ZoneId = zoneD.ZoneId, SpaceCode = "D-102", VehicleType = VehicleType.Car, SpaceStatus = SpaceStatus.Active },
                new() { ZoneId = zoneD.ZoneId, SpaceCode = "D-103", VehicleType = VehicleType.SUV, SpaceStatus = SpaceStatus.Active },
                new() { ZoneId = zoneD.ZoneId, SpaceCode = "D-104", VehicleType = VehicleType.Motorcycle, SpaceStatus = SpaceStatus.Active }
            };
            context.ParkingSpaces.AddRange(spaces);
            await context.SaveChangesAsync();

            var now = DateTime.Today.AddDays(-1);
            var pricingRules = new List<PricingRule>
            {
                new() { FacilityId = comsatsFacility.FacilityId, VehicleType = VehicleType.Car, FirstHourRate = 100m, AdditionalHourRate = 60m, DailyCap = 500m, TaxPercentage = 5m, EffectiveFrom = now, IsActive = true },
                new() { FacilityId = comsatsFacility.FacilityId, VehicleType = VehicleType.SUV, FirstHourRate = 150m, AdditionalHourRate = 80m, DailyCap = 700m, TaxPercentage = 5m, EffectiveFrom = now, IsActive = true },
                new() { FacilityId = comsatsFacility.FacilityId, VehicleType = VehicleType.Van, FirstHourRate = 180m, AdditionalHourRate = 90m, DailyCap = 850m, TaxPercentage = 5m, EffectiveFrom = now, IsActive = true },
                new() { FacilityId = comsatsFacility.FacilityId, VehicleType = VehicleType.Motorcycle, FirstHourRate = 40m, AdditionalHourRate = 20m, DailyCap = 150m, TaxPercentage = 5m, EffectiveFrom = now, IsActive = true },
                new() { FacilityId = comsatsFacility.FacilityId, VehicleType = VehicleType.EV, FirstHourRate = 120m, AdditionalHourRate = 70m, DailyCap = 600m, TaxPercentage = 5m, EffectiveFrom = now, IsActive = true },

                new() { FacilityId = cityCenterFacility.FacilityId, VehicleType = VehicleType.Car, FirstHourRate = 120m, AdditionalHourRate = 80m, DailyCap = 650m, TaxPercentage = 8m, EffectiveFrom = now, IsActive = true },
                new() { FacilityId = cityCenterFacility.FacilityId, VehicleType = VehicleType.SUV, FirstHourRate = 160m, AdditionalHourRate = 100m, DailyCap = 800m, TaxPercentage = 8m, EffectiveFrom = now, IsActive = true },
                new() { FacilityId = cityCenterFacility.FacilityId, VehicleType = VehicleType.EV, FirstHourRate = 140m, AdditionalHourRate = 80m, DailyCap = 700m, TaxPercentage = 8m, EffectiveFrom = now, IsActive = true },

                new() { FacilityId = ayubFacility.FacilityId, VehicleType = VehicleType.Car, FirstHourRate = 80m, AdditionalHourRate = 50m, DailyCap = 400m, TaxPercentage = 0m, EffectiveFrom = now, IsActive = true },
                new() { FacilityId = ayubFacility.FacilityId, VehicleType = VehicleType.SUV, FirstHourRate = 110m, AdditionalHourRate = 70m, DailyCap = 550m, TaxPercentage = 0m, EffectiveFrom = now, IsActive = true },
                new() { FacilityId = ayubFacility.FacilityId, VehicleType = VehicleType.Motorcycle, FirstHourRate = 30m, AdditionalHourRate = 15m, DailyCap = 120m, TaxPercentage = 0m, EffectiveFrom = now, IsActive = true }
            };
            context.PricingRules.AddRange(pricingRules);
            await context.SaveChangesAsync();
        }
        else
        {
            // Backfill coordinates for already-seeded facilities so the Live Map shows distinct pins
            var existing = await context.ParkingFacilities.ToListAsync();
            bool updated = false;
            foreach (var f in existing)
            {
                if (f.Name.Contains("COMSATS", StringComparison.OrdinalIgnoreCase) && Math.Abs(f.Latitude) < 0.001)
                {
                    f.Latitude = 34.1986;
                    f.Longitude = 73.2435;
                    updated = true;
                }
                else if (f.Name.Contains("City Center", StringComparison.OrdinalIgnoreCase) && (Math.Abs(f.Latitude) < 0.001 || Math.Abs(f.Latitude - 34.1986) < 0.0001))
                {
                    f.Latitude = 34.1795;
                    f.Longitude = 73.2268;
                    updated = true;
                }
            }

            if (!existing.Any(f => f.Name.Contains("Ayub Medical", StringComparison.OrdinalIgnoreCase)))
            {
                var ayub = new ParkingFacility
                {
                    Name = "Ayub Medical Complex Smart Lot",
                    Address = "Mandian, Mansehra Road",
                    City = "Abbottabad",
                    OperatingHours = "24/7",
                    TurnaroundMinutes = 5,
                    Latitude = 34.2054,
                    Longitude = 73.2498,
                    IsActive = true
                };
                context.ParkingFacilities.Add(ayub);
                await context.SaveChangesAsync();

                var zoneD = new ParkingZone { FacilityId = ayub.FacilityId, ZoneName = "Visitor Lot - Main Gate", Description = "Hospital visitor & staff bays" };
                context.ParkingZones.Add(zoneD);
                await context.SaveChangesAsync();

                context.ParkingSpaces.AddRange(
                    new ParkingSpace { ZoneId = zoneD.ZoneId, SpaceCode = "D-101", VehicleType = VehicleType.Car, SpaceStatus = SpaceStatus.Active },
                    new ParkingSpace { ZoneId = zoneD.ZoneId, SpaceCode = "D-102", VehicleType = VehicleType.Car, SpaceStatus = SpaceStatus.Active },
                    new ParkingSpace { ZoneId = zoneD.ZoneId, SpaceCode = "D-103", VehicleType = VehicleType.SUV, SpaceStatus = SpaceStatus.Active },
                    new ParkingSpace { ZoneId = zoneD.ZoneId, SpaceCode = "D-104", VehicleType = VehicleType.Motorcycle, SpaceStatus = SpaceStatus.Active }
                );
                var now = DateTime.Today.AddDays(-1);
                context.PricingRules.AddRange(
                    new PricingRule { FacilityId = ayub.FacilityId, VehicleType = VehicleType.Car, FirstHourRate = 80m, AdditionalHourRate = 50m, DailyCap = 400m, TaxPercentage = 0m, EffectiveFrom = now, IsActive = true },
                    new PricingRule { FacilityId = ayub.FacilityId, VehicleType = VehicleType.SUV, FirstHourRate = 110m, AdditionalHourRate = 70m, DailyCap = 550m, TaxPercentage = 0m, EffectiveFrom = now, IsActive = true },
                    new PricingRule { FacilityId = ayub.FacilityId, VehicleType = VehicleType.Motorcycle, FirstHourRate = 30m, AdditionalHourRate = 15m, DailyCap = 120m, TaxPercentage = 0m, EffectiveFrom = now, IsActive = true }
                );
                updated = true;
            }

            if (updated) await context.SaveChangesAsync();
        }

        // Ensure additional Abbottabad facilities exist (idempotent for existing & fresh DBs)
        await EnsureAbbottabadFacilityAsync(
            context,
            name: "Supply Bazaar Smart Parking",
            address: "Supply Bazaar, Main Mansehra Road",
            operatingHours: "07:00 - 23:00",
            turnaroundMinutes: 5,
            lat: 34.1618,
            lng: 73.2194,
            zoneName: "Main Bazaar Level",
            zoneDesc: "Shopper & commercial bays",
            spaces: [("SB-101", VehicleType.Car), ("SB-102", VehicleType.Car), ("SB-103", VehicleType.SUV), ("SB-104", VehicleType.Motorcycle), ("SB-105", VehicleType.Motorcycle)],
            firstHrCar: 90m, addlHrCar: 50m, dailyCapCar: 450m, taxPct: 5m);

        await EnsureAbbottabadFacilityAsync(
            context,
            name: "Fawara Chowk Central Plaza Lot",
            address: "Fawara Chowk, Cantt Bazaar",
            operatingHours: "24/7",
            turnaroundMinutes: 5,
            lat: 34.1512,
            lng: 73.2136,
            zoneName: "Cantt Central Deck",
            zoneDesc: "24/7 central market & cantt parking",
            spaces: [("FC-101", VehicleType.Car), ("FC-102", VehicleType.Car), ("FC-103", VehicleType.SUV), ("FC-104", VehicleType.Van), ("FC-105", VehicleType.EV)],
            firstHrCar: 110m, addlHrCar: 70m, dailyCapCar: 550m, taxPct: 5m);

        await EnsureAbbottabadFacilityAsync(
            context,
            name: "Jadoon Plaza & Mall Parking",
            address: "Mansehra Road, Mandian",
            operatingHours: "09:00 - 23:30",
            turnaroundMinutes: 10,
            lat: 34.1912,
            lng: 73.2372,
            zoneName: "Basement Covered Garage",
            zoneDesc: "Covered mall & dining parking with EV bay",
            spaces: [("JP-101", VehicleType.Car), ("JP-102", VehicleType.Car), ("JP-103", VehicleType.Car), ("JP-104", VehicleType.SUV), ("JP-105", VehicleType.EV), ("JP-106", VehicleType.Motorcycle)],
            firstHrCar: 120m, addlHrCar: 75m, dailyCapCar: 600m, taxPct: 8m);

        await EnsureAbbottabadFacilityAsync(
            context,
            name: "PMA Kakul Road Visitor Parking",
            address: "Kakul Road, Near Abbottabad Stadium",
            operatingHours: "06:00 - 22:00",
            turnaroundMinutes: 0,
            lat: 34.1725,
            lng: 73.2358,
            zoneName: "Stadium & Kakul Lot",
            zoneDesc: "Open-air visitor & event parking",
            spaces: [("KR-101", VehicleType.Car), ("KR-102", VehicleType.Car), ("KR-103", VehicleType.SUV), ("KR-104", VehicleType.Van), ("KR-105", VehicleType.Motorcycle)],
            firstHrCar: 70m, addlHrCar: 40m, dailyCapCar: 350m, taxPct: 0m);

        await EnsureAbbottabadFacilityAsync(
            context,
            name: "Shimla Hill Viewpoint Parking",
            address: "Shimla Hill Road, Abbottabad",
            operatingHours: "07:00 - 21:00",
            turnaroundMinutes: 5,
            lat: 34.1585,
            lng: 73.2042,
            zoneName: "Hilltop Tourist Bay",
            zoneDesc: "Scenic viewpoint parking for cars, SUVs & vans",
            spaces: [("SH-101", VehicleType.Car), ("SH-102", VehicleType.Car), ("SH-103", VehicleType.SUV), ("SH-104", VehicleType.Van)],
            firstHrCar: 80m, addlHrCar: 50m, dailyCapCar: 400m, taxPct: 0m);

        // 4. Seed Discounts
        if (!await context.Discounts.AnyAsync())
        {
            context.Discounts.AddRange(
                new Discount
                {
                    Code = "STUDENT15",
                    Description = "15% University Student Discount",
                    DiscountType = DiscountType.Percentage,
                    DiscountValue = 15m,
                    ValidFrom = DateTime.Today.AddDays(-30),
                    ValidTo = DateTime.Today.AddYears(1),
                    IsActive = true
                },
                new Discount
                {
                    Code = "FLAT50",
                    Description = "PKR 50 Off Parking Bill",
                    DiscountType = DiscountType.FixedAmount,
                    DiscountValue = 50m,
                    ValidFrom = DateTime.Today.AddDays(-30),
                    ValidTo = DateTime.Today.AddYears(1),
                    IsActive = true
                });
            await context.SaveChangesAsync();
        }

        // 5. Seed Sample Customer Vehicles
        if (!await context.Vehicles.AnyAsync())
        {
            context.Vehicles.AddRange(
                new Vehicle
                {
                    OwnerUserId = customerUser.Id,
                    RegistrationNumber = "ICT-2026",
                    VehicleType = VehicleType.Car,
                    Make = "Honda",
                    Model = "Civic",
                    Color = "Silver",
                    IsActive = true
                },
                new Vehicle
                {
                    OwnerUserId = customerUser.Id,
                    RegistrationNumber = "ABT-450",
                    VehicleType = VehicleType.Motorcycle,
                    Make = "Honda",
                    Model = "CG 125",
                    Color = "Black",
                    IsActive = true
                });
            await context.SaveChangesAsync();
        }

        // 6. Seed Initial Facility Reviews
        if (!await context.FacilityReviews.AnyAsync())
        {
            var allFacilities = await context.ParkingFacilities.ToListAsync();
            var comments = new[]
            {
                "Clean, well-lit bays and smooth gate entry.",
                "Easy to find on the map and very fair hourly rates.",
                "Quick QR check-in and helpful gate staff."
            };
            int idx = 0;
            foreach (var f in allFacilities.Take(6))
            {
                context.FacilityReviews.Add(new FacilityReview
                {
                    FacilityId = f.FacilityId,
                    CustomerId = customerUser.Id,
                    Rating = idx % 3 == 0 ? 5 : 4,
                    Comment = comments[idx % comments.Length],
                    CreatedAt = DateTime.Now.AddDays(-idx)
                });
                idx++;
            }
            await context.SaveChangesAsync();
        }

        // 7. Seed Initial Audit Log
        if (!await context.AuditLogs.AnyAsync())
        {
            context.AuditLogs.Add(new AuditLog
            {
                UserId = adminUser.Id,
                UserName = adminUser.Email,
                Action = "SystemInitialized",
                EntityName = "Database",
                EntityId = "Seed",
                Timestamp = DateTime.Now,
                Details = "Initial roles, demo accounts, facilities, spaces, pricing rules, and discounts seeded."
            });
            await context.SaveChangesAsync();
        }
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string password,
        string fullName,
        string role)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user == null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = fullName,
                EmailConfirmed = true,
                IsActive = true
            };
            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                throw new Exception($"Failed to seed user {email}: {string.Join(", ", result.Errors.Select(e => e.Description))}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            await userManager.AddToRoleAsync(user, role);
        }

        return user;
    }

    private static async Task EnsureAbbottabadFacilityAsync(
        ApplicationDbContext context,
        string name,
        string address,
        string operatingHours,
        int turnaroundMinutes,
        double lat,
        double lng,
        string zoneName,
        string zoneDesc,
        (string Code, VehicleType Type)[] spaces,
        decimal firstHrCar,
        decimal addlHrCar,
        decimal dailyCapCar,
        decimal taxPct)
    {
        if (await context.ParkingFacilities.AnyAsync(f => f.Name == name))
            return;

        var facility = new ParkingFacility
        {
            Name = name,
            Address = address,
            City = "Abbottabad",
            OperatingHours = operatingHours,
            TurnaroundMinutes = turnaroundMinutes,
            Latitude = lat,
            Longitude = lng,
            IsActive = true
        };
        context.ParkingFacilities.Add(facility);
        await context.SaveChangesAsync();

        var zone = new ParkingZone
        {
            FacilityId = facility.FacilityId,
            ZoneName = zoneName,
            Description = zoneDesc,
            IsActive = true
        };
        context.ParkingZones.Add(zone);
        await context.SaveChangesAsync();

        context.ParkingSpaces.AddRange(spaces.Select(s => new ParkingSpace
        {
            ZoneId = zone.ZoneId,
            SpaceCode = s.Code,
            VehicleType = s.Type,
            SpaceStatus = SpaceStatus.Active,
            IsActive = true
        }));

        var now = DateTime.Today.AddDays(-1);
        var distinctTypes = spaces.Select(s => s.Type).Distinct();
        foreach (var vt in distinctTypes)
        {
            decimal mult = vt switch
            {
                VehicleType.Motorcycle => 0.40m,
                VehicleType.SUV => 1.35m,
                VehicleType.Van => 1.55m,
                VehicleType.EV => 1.20m,
                _ => 1.00m
            };

            context.PricingRules.Add(new PricingRule
            {
                FacilityId = facility.FacilityId,
                VehicleType = vt,
                FirstHourRate = Math.Round(firstHrCar * mult, 0),
                AdditionalHourRate = Math.Round(addlHrCar * mult, 0),
                DailyCap = Math.Round(dailyCapCar * mult, 0),
                TaxPercentage = taxPct,
                EffectiveFrom = now,
                IsActive = true
            });
        }

        await context.SaveChangesAsync();
    }
}
