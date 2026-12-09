using Daqeeqa.Domain.Identity;
using Daqeeqa.Domain.Geography;
using Daqeeqa.Domain.Catalog;
using Daqeeqa.Domain.Ordering;
using Daqeeqa.Domain.Delivery;
using Daqeeqa.Domain.Finance;
using Daqeeqa.Domain.Support;
using Daqeeqa.Domain.Notifications;
using Daqeeqa.Domain.Operations;
using Microsoft.EntityFrameworkCore;
namespace Daqeeqa.Infrastructure.Persistence;
internal static class DomainModel
{
    public static void Configure(ModelBuilder model)
    {
        model.Entity<User>(e =>
        {
            e.ToTable("users", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Phone).HasMaxLength(32).IsRequired();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();
            e.Property(x => x.Email).HasMaxLength(254);
            e.Property(x => x.StaffPasswordHash).HasMaxLength(256);


            e.HasIndex(x => x.Phone).IsUnique();
            e.HasIndex(x => x.Status);
        });

        model.Entity<UserPreference>(e =>
        {
            e.ToTable("user_preferences","identity", t =>
            {
                t.HasCheckConstraint("ck_preferences_audience","\"Audience\" IN (1, 2)");
                t.HasCheckConstraint("ck_preferences_language","\"Language\" = 'ar'");
                t.HasCheckConstraint("ck_preferences_location","(\"Audience\" = 1 AND \"LocationEnabled\" IS NULL) OR (\"Audience\" = 2 AND \"LocationEnabled\" IS NOT NULL)");
            });
            e.HasKey(x=>x.Id);
            e.Property(x=>x.Id).ValueGeneratedNever();
            e.HasIndex(x=>new{x.UserId,x.Audience}).IsUnique();
            e.Property(x=>x.Version).IsRowVersion();
            e.Property(x=>x.Language).HasMaxLength(8).IsRequired();
            e.HasOne<User>().WithMany().HasForeignKey(x=>x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<Role>(e =>
        {
            e.ToTable("roles", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Code).HasMaxLength(64).IsRequired();
            e.Property(x => x.Name).HasMaxLength(128).IsRequired();


            e.HasIndex(x => x.Code).IsUnique();
        });

        model.Entity<UserRole>(e =>
        {
            e.ToTable("user_roles", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();


            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Role>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.UserId, x.RoleId }).IsUnique();
        });

        model.Entity<Session>(e =>
        {
            e.ToTable("sessions", "identity", t =>
            {
                t.HasCheckConstraint("ck_sessions_1", "\"ExpiresAt\" > \"CreatedAt\"");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            e.Property(x => x.AccessTokenHash).HasMaxLength(64);
            e.HasIndex(x => x.AccessTokenHash).IsUnique();
            e.HasIndex(x => x.FamilyId);

            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => new { x.UserId, x.ExpiresAt });
        });

        model.Entity<OtpChallenge>(e =>
        {
            e.ToTable("otp_challenges", "identity", t =>
            {
                t.HasCheckConstraint("ck_otp_attempts", "\"FailedAttempts\" BETWEEN 0 AND 5");
                t.HasCheckConstraint("ck_otp_expiry", "\"ExpiresAt\" > \"CreatedAt\"");
                t.HasCheckConstraint("ck_otp_audience", "\"Audience\" IN (1, 2, 3)");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Phone).HasMaxLength(13).IsRequired();
            e.Property(x => x.CodeDigest).HasMaxLength(64).IsRequired();
            e.Property(x => x.StaffCredentialDigest).HasMaxLength(64);
            e.Property(x => x.RegistrationDigest).HasMaxLength(64);
            e.HasIndex(x => x.RegistrationDigest).IsUnique();
            e.HasOne<User>().WithMany().HasForeignKey(x => x.StaffUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.Phone, x.Audience, x.CreatedAt });
            e.HasIndex(x => x.ExpiresAt);
        });

        model.Entity<StaffLoginAttempt>(e =>
        {
            e.ToTable("staff_login_attempts", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.SubjectDigest).HasMaxLength(64).IsRequired();
            e.HasIndex(x => new { x.SubjectDigest, x.CreatedAt });
            e.HasIndex(x => x.CreatedAt);
        });

        model.Entity<CourierProfile>(e =>
        {
            e.ToTable("courier_profiles", "identity");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.VehicleType).HasMaxLength(64).IsRequired();
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();
            e.Property(x => x.ProtectedIdentityNumber).HasMaxLength(256);
            e.Property(x => x.MaskedIdentityNumber).HasMaxLength(32);

            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.UserId).IsUnique();
            e.HasIndex(x => x.Status);
        });

        model.Entity<Address>(e =>
        {
            e.ToTable("addresses", "geography", t =>
            {
                t.HasCheckConstraint("ck_addresses_1", "\"Latitude\" BETWEEN -90 AND 90");
                t.HasCheckConstraint("ck_addresses_2", "\"Longitude\" BETWEEN -180 AND 180");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Label).HasMaxLength(120).IsRequired();
            e.Property(x => x.Street).HasMaxLength(300).IsRequired();
            e.Property(x => x.Landmark).HasMaxLength(200);
            e.Property(x => x.Latitude).HasPrecision(10, 7);
            e.Property(x => x.Longitude).HasPrecision(10, 7);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.UserId);
        });

        model.Entity<Zone>(e =>
        {
            e.ToTable("zones", "geography");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.BoundaryJson).HasMaxLength(65536).IsRequired();


            e.HasIndex(x => x.IsActive);
        });

        model.Entity<DeliveryRate>(e =>
        {
            e.ToTable("delivery_rates", "geography", t =>
            {
                t.HasCheckConstraint("ck_delivery_rates_1", "\"AmountMinor\" >= 0");
                t.HasCheckConstraint("ck_delivery_rates_2", "\"EffectiveTo\" IS NULL OR \"EffectiveTo\" > \"EffectiveFrom\"");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();

            e.HasOne<Zone>().WithMany().HasForeignKey(x => x.ZoneId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ZoneId, x.EffectiveFrom }).IsUnique();
        });

        model.Entity<Restaurant>(e =>
        {
            e.ToTable("restaurants", "catalog", t =>
            {
                t.HasCheckConstraint("ck_restaurants_1", "\"Latitude\" BETWEEN -90 AND 90");
                t.HasCheckConstraint("ck_restaurants_2", "\"Longitude\" BETWEEN -180 AND 180");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.Phone).HasMaxLength(32);
            e.Property(x => x.Address).HasMaxLength(300);
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();
            e.Property(x => x.Latitude).HasPrecision(10, 7);
            e.Property(x => x.Longitude).HasPrecision(10, 7);

            e.HasIndex(x => new { x.Status, x.Name });
        });

        model.Entity<RestaurantOpeningInterval>(e =>
        {
            e.ToTable("restaurant_opening_intervals","catalog", t =>
            {
                t.HasCheckConstraint("ck_restaurant_hours_day", "\"Day\" BETWEEN 0 AND 6");
                t.HasCheckConstraint("ck_restaurant_hours_range", "\"StartMinute\" BETWEEN 0 AND 1439 AND \"EndMinute\" BETWEEN 0 AND 1440 AND \"StartMinute\" <> \"EndMinute\"");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.HasOne<Restaurant>().WithMany().HasForeignKey(x => x.RestaurantId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new {x.RestaurantId,x.Day,x.StartMinute}).IsUnique();
        });

        model.Entity<Menu>(e =>
        {
            e.ToTable("menus", "catalog");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();

            e.HasOne<Restaurant>().WithMany().HasForeignKey(x => x.RestaurantId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.RestaurantId, x.IsActive });
        });

        model.Entity<Category>(e =>
        {
            e.ToTable("categories", "catalog");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();


            e.HasIndex(x => new { x.IsActive, x.SortOrder });
        });

        model.Entity<Meal>(e =>
        {
            e.ToTable("meals", "catalog", t =>
            {
                t.HasCheckConstraint("ck_meals_1", "\"AmountMinor\" >= 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.ImageKey).HasMaxLength(512);

            e.HasOne<Menu>().WithMany().HasForeignKey(x => x.MenuId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.MenuId, x.IsAvailable });
            e.HasIndex(x => new { x.CategoryId, x.IsAvailable });
        });

        model.Entity<OptionGroup>(e =>
        {
            e.ToTable("option_groups", "catalog", t =>
            {
                t.HasCheckConstraint("ck_option_groups_1", "\"MinSelections\" >= 0 AND \"MaxSelections\" >= \"MinSelections\"");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();

            e.HasOne<Meal>().WithMany().HasForeignKey(x => x.MealId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.MealId);
        });

        model.Entity<MealOption>(e =>
        {
            e.ToTable("meal_options", "catalog", t =>
            {
                t.HasCheckConstraint("ck_meal_options_1", "\"AmountMinor\" >= 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();

            e.HasOne<OptionGroup>().WithMany().HasForeignKey(x => x.OptionGroupId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.OptionGroupId, x.IsAvailable });
        });

        model.Entity<Offer>(e =>
        {
            e.ToTable("offers", "catalog", t =>
            {
                t.HasCheckConstraint("ck_offers_1", "\"Value\" >= 0");
                t.HasCheckConstraint("ck_offers_2", "\"EndsAt\" > \"StartsAt\"");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Name).HasMaxLength(160).IsRequired();
            e.Property(x => x.Kind).HasMaxLength(32).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();


            e.HasIndex(x => new { x.Status, x.StartsAt, x.EndsAt });
        });

        model.Entity<OfferMeal>(e =>
        {
            e.ToTable("offer_meals", "catalog");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();


            e.HasOne<Offer>().WithMany().HasForeignKey(x => x.OfferId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Meal>().WithMany().HasForeignKey(x => x.MealId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.OfferId, x.MealId }).IsUnique();
        });

        model.Entity<Favorite>(e =>
        {
            e.ToTable("favorites", "catalog");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();


            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Meal>().WithMany().HasForeignKey(x => x.MealId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.UserId, x.MealId }).IsUnique();
        });

        model.Entity<Order>(e =>
        {
            e.ToTable("orders", "ordering", t =>
            {
                t.HasCheckConstraint("ck_orders_1", "\"Latitude\" BETWEEN -90 AND 90");
                t.HasCheckConstraint("ck_orders_2", "\"Longitude\" BETWEEN -180 AND 180");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.AddressSnapshot).HasMaxLength(2000).IsRequired();
            e.Property(x => x.Latitude).HasPrecision(10, 7);
            e.Property(x => x.Longitude).HasPrecision(10, 7);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Address>().WithMany().HasForeignKey(x => x.AddressId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.CustomerId, x.CreatedAt });
            e.HasIndex(x => new { x.Status, x.CreatedAt });
        });

        model.Entity<OrderItem>(e =>
        {
            e.ToTable("order_items", "ordering", t =>
            {
                t.HasCheckConstraint("ck_order_items_1", "\"Quantity\" > 0");
                t.HasCheckConstraint("ck_order_items_2", "\"UnitAmountMinor\" >= 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.MealName).HasMaxLength(160).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();

            e.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Meal>().WithMany().HasForeignKey(x => x.MealId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.OrderId);
        });

        model.Entity<OrderItemOption>(e =>
        {
            e.ToTable("order_item_options", "ordering", t =>
            {
                t.HasCheckConstraint("ck_order_item_options_1", "\"Quantity\" > 0");
                t.HasCheckConstraint("ck_order_item_options_2", "\"UnitAmountMinor\" >= 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.OptionName).HasMaxLength(160).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();

            e.HasOne<OrderItem>().WithMany().HasForeignKey(x => x.OrderItemId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<MealOption>().WithMany().HasForeignKey(x => x.MealOptionId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.OrderItemId, x.MealOptionId }).IsUnique();
        });

        model.Entity<PriceSnapshot>(e =>
        {
            e.ToTable("price_snapshots", "ordering", t =>
            {
                t.HasCheckConstraint("ck_price_snapshots_1", "\"SubtotalMinor\" >= 0 AND \"DiscountMinor\" >= 0 AND \"DeliveryMinor\" >= 0 AND \"TotalMinor\" >= 0");
                t.HasCheckConstraint("ck_price_snapshots_2", "\"DiscountMinor\" <= \"SubtotalMinor\"");
                t.HasCheckConstraint("ck_price_snapshots_3", "\"TotalMinor\"::numeric = \"SubtotalMinor\"::numeric - \"DiscountMinor\"::numeric + \"DeliveryMinor\"::numeric");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();

            e.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.OrderId).IsUnique();
        });

        model.Entity<OrderHistory>(e =>
        {
            e.ToTable("order_history", "ordering");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.FromStatus).HasMaxLength(32);
            e.Property(x => x.ToStatus).HasMaxLength(32).IsRequired();
            e.Property(x => x.ReasonCode).HasMaxLength(64);

            e.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.OrderId, x.OccurredAt });
        });

        model.Entity<Delivery>(e =>
        {
            e.ToTable("deliveries", "delivery");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();

            e.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.OrderId);
            e.HasIndex(x => new { x.Status, x.CreatedAt });
        });

        model.Entity<Assignment>(e =>
        {
            e.ToTable("assignments", "delivery", t =>
            {
                t.HasCheckConstraint("ck_assignments_1", "\"ExpiresAt\" IS NULL OR \"ExpiresAt\" > \"OfferedAt\"");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();

            e.HasOne<Delivery>().WithMany().HasForeignKey(x => x.DeliveryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<CourierProfile>().WithMany().HasForeignKey(x => x.CourierId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.DeliveryId, x.Status });
            e.HasIndex(x => new { x.CourierId, x.Status });
        });

        model.Entity<LocationSample>(e =>
        {
            e.ToTable("location_samples", "delivery", t =>
            {
                t.HasCheckConstraint("ck_location_samples_1", "\"Latitude\" BETWEEN -90 AND 90");
                t.HasCheckConstraint("ck_location_samples_2", "\"Longitude\" BETWEEN -180 AND 180");
                t.HasCheckConstraint("ck_location_samples_3", "\"Sequence\" >= 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();

            e.Property(x => x.Latitude).HasPrecision(10, 7);
            e.Property(x => x.Longitude).HasPrecision(10, 7);
            e.HasOne<CourierProfile>().WithMany().HasForeignKey(x => x.CourierId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Delivery>().WithMany().HasForeignKey(x => x.DeliveryId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.CourierId, x.StreamId, x.Sequence }).IsUnique();
            e.HasIndex(x => new { x.DeliveryId, x.CapturedAt });
        });

        model.Entity<CashEntry>(e =>
        {
            e.ToTable("cash_entries", "finance", t =>
            {
                t.HasCheckConstraint("ck_cash_entries_1", "\"AmountMinor\" <> 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Kind).HasMaxLength(32).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Reference).HasMaxLength(128).IsRequired();

            e.HasOne<CourierProfile>().WithMany().HasForeignKey(x => x.CourierId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.Reference).IsUnique();
            e.HasIndex(x => new { x.CourierId, x.CreatedAt });
            e.HasIndex(x => x.OrderId);
        });

        model.Entity<Settlement>(e =>
        {
            e.ToTable("settlements", "finance", t =>
            {
                t.HasCheckConstraint("ck_settlements_1", "\"RequestedAmountMinor\" > 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();
            e.Property(x => x.ReceiptReference).HasMaxLength(128);

            e.HasOne<CourierProfile>().WithMany().HasForeignKey(x => x.CourierId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.ReviewedById).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.CourierId, x.Status });
            e.HasIndex(x => x.ReceiptReference).IsUnique();
        });

        model.Entity<SettlementItem>(e =>
        {
            e.ToTable("settlement_items", "finance", t =>
            {
                t.HasCheckConstraint("ck_settlement_items_1", "\"AmountMinor\" > 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();


            e.HasOne<Settlement>().WithMany().HasForeignKey(x => x.SettlementId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<CashEntry>().WithMany().HasForeignKey(x => x.CashEntryId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.SettlementId, x.CashEntryId }).IsUnique();
            e.HasIndex(x => x.CashEntryId);
        });

        model.Entity<Ticket>(e =>
        {
            e.ToTable("tickets", "support");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Subject).HasMaxLength(200).IsRequired();
            e.Property(x => x.Status).HasMaxLength(32).IsRequired();

            e.HasOne<User>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Order>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.AssignedToId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.CustomerId, x.CreatedAt });
            e.HasIndex(x => new { x.Status, x.CreatedAt });
        });

        model.Entity<Message>(e =>
        {
            e.ToTable("messages", "support");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Body).HasMaxLength(4000).IsRequired();

            e.HasOne<Ticket>().WithMany().HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.SenderId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.TicketId, x.SenderId, x.ClientMessageId }).IsUnique();
            e.HasIndex(x => new { x.TicketId, x.CreatedAt });
        });

        model.Entity<Notification>(e =>
        {
            e.ToTable("notifications", "notifications");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Kind).HasMaxLength(64).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Body).HasMaxLength(2000).IsRequired();

            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.UserId, x.ReadAt, x.CreatedAt });
        });

        model.Entity<AuditEntry>(e =>
        {
            e.ToTable("audit_entries", "operations");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Action).HasMaxLength(128).IsRequired();
            e.Property(x => x.TargetType).HasMaxLength(128).IsRequired();
            e.Property(x => x.CorrelationId).HasMaxLength(128).IsRequired();

            e.HasOne<User>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.TargetType, x.TargetId, x.OccurredAt });
            e.HasIndex(x => new { x.ActorId, x.OccurredAt });
        });

        model.Entity<OutboxMessage>(e =>
        {
            e.ToTable("outbox_messages", "operations", t =>
            {
                t.HasCheckConstraint("ck_outbox_messages_1", "\"Attempts\" >= 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Kind).HasMaxLength(128).IsRequired();
            e.Property(x => x.Payload).HasMaxLength(65536).IsRequired();


            e.HasIndex(x => new { x.PublishedAt, x.OccurredAt });
        });

        model.Entity<IdempotencyRecord>(e =>
        {
            e.ToTable("idempotency_records", "operations", t =>
            {
                t.HasCheckConstraint("ck_idempotency_records_1", "\"ExpiresAt\" > \"CreatedAt\"");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Version).IsRowVersion();
            e.Property(x => x.Operation).HasMaxLength(128).IsRequired();
            e.Property(x => x.Key).HasMaxLength(128).IsRequired();
            e.Property(x => x.RequestHash).HasMaxLength(128).IsRequired();

            e.HasOne<User>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ActorId, x.Operation, x.Key }).IsUnique();
            e.HasIndex(x => x.ExpiresAt);
        });
    }
}
