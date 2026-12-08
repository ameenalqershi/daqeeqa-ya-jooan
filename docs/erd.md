# FND-04 — Relational foundation
34 business tables across 9 schemas. UUID PKs, restrictive FK deletes, PostgreSQL xmin concurrency token (opaque uint; not a business revision or timestamp), UTC timestamptz; integer minor-unit monetary amounts with currency code. Currency exponent, cancellation, assignment arbitration, settlement allocation and status transitions remain ARC-06/07 / BE work. No API contract is published here.

```mermaid
erDiagram
    User ||--o{ UserRole : UserId
    Role ||--o{ UserRole : RoleId
    User ||--o{ Session : UserId
    User ||--o{ CourierProfile : UserId
    User ||--o{ Address : UserId
    Zone ||--o{ DeliveryRate : ZoneId
    Restaurant ||--o{ Menu : RestaurantId
    Menu ||--o{ Meal : MenuId
    Category ||--o{ Meal : CategoryId
    Meal ||--o{ OptionGroup : MealId
    OptionGroup ||--o{ MealOption : OptionGroupId
    Offer ||--o{ OfferMeal : OfferId
    Meal ||--o{ OfferMeal : MealId
    User ||--o{ Favorite : UserId
    Meal ||--o{ Favorite : MealId
    User ||--o{ Order : CustomerId
    Address ||--o{ Order : AddressId
    Order ||--o{ OrderItem : OrderId
    Meal ||--o{ OrderItem : MealId
    OrderItem ||--o{ OrderItemOption : OrderItemId
    MealOption ||--o{ OrderItemOption : MealOptionId
    Order ||--o{ PriceSnapshot : OrderId
    Order ||--o{ OrderHistory : OrderId
    User ||--o{ OrderHistory : ActorId
    Order ||--o{ Delivery : OrderId
    Delivery ||--o{ Assignment : DeliveryId
    CourierProfile ||--o{ Assignment : CourierId
    CourierProfile ||--o{ LocationSample : CourierId
    Delivery ||--o{ LocationSample : DeliveryId
    CourierProfile ||--o{ CashEntry : CourierId
    Order ||--o{ CashEntry : OrderId
    CourierProfile ||--o{ Settlement : CourierId
    User ||--o{ Settlement : ReviewedById
    Settlement ||--o{ SettlementItem : SettlementId
    CashEntry ||--o{ SettlementItem : CashEntryId
    User ||--o{ Ticket : CustomerId
    Order ||--o{ Ticket : OrderId
    User ||--o{ Ticket : AssignedToId
    Ticket ||--o{ Message : TicketId
    User ||--o{ Message : SenderId
    User ||--o{ Notification : UserId
    User ||--o{ AuditEntry : ActorId
    User ||--o{ IdempotencyRecord : ActorId
```

| Schema | Table | Foreign keys | Explicit unique/index |
|---|---|---|---|
| identity | users | — | !Phone; Status |
| identity | roles | — | !Code |
| identity | user_roles | UserId:User, RoleId:Role | !UserId,RoleId |
| identity | sessions | UserId:User | !TokenHash; UserId,ExpiresAt |
| identity | courier_profiles | UserId:User | !UserId; Status |
| geography | addresses | UserId:User | UserId |
| geography | zones | — | IsActive |
| geography | delivery_rates | ZoneId:Zone | !ZoneId,EffectiveFrom |
| catalog | restaurants | — | Status,Name |
| catalog | menus | RestaurantId:Restaurant | RestaurantId,IsActive |
| catalog | categories | — | IsActive,SortOrder |
| catalog | meals | MenuId:Menu, CategoryId:Category | MenuId,IsAvailable; CategoryId,IsAvailable |
| catalog | option_groups | MealId:Meal | MealId |
| catalog | meal_options | OptionGroupId:OptionGroup | OptionGroupId,IsAvailable |
| catalog | offers | — | Status,StartsAt,EndsAt |
| catalog | offer_meals | OfferId:Offer, MealId:Meal | !OfferId,MealId |
| catalog | favorites | UserId:User, MealId:Meal | !UserId,MealId |
| ordering | orders | CustomerId:User, AddressId:Address | CustomerId,CreatedAt; Status,CreatedAt |
| ordering | order_items | OrderId:Order, MealId:Meal | OrderId |
| ordering | order_item_options | OrderItemId:OrderItem, MealOptionId:MealOption | !OrderItemId,MealOptionId |
| ordering | price_snapshots | OrderId:Order | !OrderId |
| ordering | order_history | OrderId:Order, ActorId:User | OrderId,OccurredAt |
| delivery | deliveries | OrderId:Order | OrderId; Status,CreatedAt |
| delivery | assignments | DeliveryId:Delivery, CourierId:CourierProfile | DeliveryId,Status; CourierId,Status |
| delivery | location_samples | CourierId:CourierProfile, DeliveryId:Delivery | !CourierId,StreamId,Sequence; DeliveryId,CapturedAt |
| finance | cash_entries | CourierId:CourierProfile, OrderId:Order | !Reference; CourierId,CreatedAt; OrderId |
| finance | settlements | CourierId:CourierProfile, ReviewedById:User | CourierId,Status; !ReceiptReference |
| finance | settlement_items | SettlementId:Settlement, CashEntryId:CashEntry | !SettlementId,CashEntryId; CashEntryId |
| support | tickets | CustomerId:User, OrderId:Order, AssignedToId:User | CustomerId,CreatedAt; Status,CreatedAt |
| support | messages | TicketId:Ticket, SenderId:User | !TicketId,SenderId,ClientMessageId; TicketId,CreatedAt |
| notifications | notifications | UserId:User | UserId,ReadAt,CreatedAt |
| operations | audit_entries | ActorId:User | TargetType,TargetId,OccurredAt; ActorId,OccurredAt |
| operations | outbox_messages | — | PublishedAt,OccurredAt |
| operations | idempotency_records | ActorId:User | !ActorId,Operation,Key; ExpiresAt |

EF guard rejects changes/deletes to cash entries, audit entries, order history and price snapshots through SaveChanges; direct SQL and ExecuteUpdate/Delete require separate DB role/trigger protection before finance production. Domain models are persistence-neutral foundations, not completed aggregates or use cases. A cash reference and idempotency key are unique; business replay, one active assignment, collection dedupe per order, cross-row currency/ownership invariants, role policies, and immutable financial transactions must be enforced in subsequent BE tasks. No single-restaurant or one-delivery-per-order constraint imposed before policy approval. Location retention and zone polygon validation are pending. No real data.
