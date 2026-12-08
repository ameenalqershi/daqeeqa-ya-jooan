# ARC-02 — المعمارية
Modular Monolith / Clean Architecture، مطابق نمط الربيع. .NET 10 LTS، ASP.NET Core، EF Core/PostgreSQL (تهيئة التخزين FND-03/04)، Flutter/Dart/Riverpod، OpenAPI v1. SignalR/PostGIS إضافات مقترحة تحتاج اعتماد ADR.
```mermaid
flowchart TD
 C[Customer Flutter] --> API[ASP.NET Core API]
 D[Courier Flutter] --> API
 A[Admin Flutter] --> API
 API --> APP[Application]
 API --> INF[Infrastructure]
 INF --> APP
 APP --> DOM[Domain]
 INF --> DB[(PostgreSQL)]
```
Domain مستقل عن EF/API؛ Application يعتمد Domain ويحدد use cases/ports؛ Infrastructure ينفذ ports؛ API composition root. وحدات Identity, Catalog, Geography, Ordering, Dispatch, Delivery, CashLedger, Support, Notifications, Administration؛ لا وصول عشوائي إلى جداول وحدة أخرى، لا circular references. معاملات ذرية وoutbox.
## قواعد التكامل
السيرفر مصدر السعر والحالة والصلاحيات؛ DTOs منفصلة عن EF entities. OpenAPI مصدر الأنواع والعملاء الثلاثة. API versioning، ProblemDetails، UUID، UTC، money integer minor units مع currency، optimistic concurrency، persistent idempotency. لا إعلان endpoints غير منفذة.
## دورة الحالات (مقترح ARC-06)
Order: Placed → Confirmed → Preparing → ReadyForPickup → PickedUp → Delivered؛ Cancelled/DeliveryFailed بفروع مقيدة. Delivery: Unassigned → Offered → Assigned → EnRouteToRestaurant → AtRestaurant → PickedUp → EnRouteToCustomer → AtCustomer → Delivered/Failed. Cash: Pending → Collected → Settled؛ التسوية لا تغيّر حالة الطلب. تعتمد transition matrix قبل التنفيذ.
