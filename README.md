# دقيقة ياجوعان | Daqeeqa Ya Jooan
منصة توصيل وجبات في عدن: تطبيق العميل، الموصل، والبورتال الإداري. Backend مركزي واحد.
- [Trello](https://trello.com/b/Gp552FOw) — مصدر المهام والحالة.
- [Figma](https://www.figma.com/design/YtFZP1HHIKaxZuPy6WxqNJ) — مرجع التصميم (C01–C29، D01–D23، A01–A34).
- [Architecture](docs/architecture.md) · [Development](docs/development.md) · [Roadmap](docs/roadmap.md) · [Design handoff](docs/design-handoff.md)
## حالة المستودع
تأسيس FND-01/FND-02: حل .NET 10 وطبقات ومداخل تطبيقات Flutter موثقة؛ لا توجد عمليات طلب أو دفع أو مصادقة إنتاجية بعد. لا يُعلن اكتمال أي مهمة دون اختبارات ومراجعة.
## التشغيل
```sh
cd backend
dotnet restore Daqeeqa.sln
dotnet build Daqeeqa.sln --no-restore
dotnet test Daqeeqa.sln --no-build
dotnet run --project src/Daqeeqa.Api -- --urls http://127.0.0.1:5080
# GET http://127.0.0.1:5080/health/live
```
حقوق المشروع محفوظة للمالك؛ لا رخصة مفتوحة دون موافقته.
