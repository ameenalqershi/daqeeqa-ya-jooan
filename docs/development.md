# بيئة التطوير
.NET 10 SDK (global.json)، Git، Docker Compose، PostgreSQL، Flutter/Dart/Riverpod، Android Studio؛ Xcode على macOS لـ iOS. xUnit/Widget/Golden/Integration tests.
تشغيل البيئة المحلية: راجع [infra](../infra/README.md). إعدادات اتصال قاعدة البيانات إلزامية؛ لا تضع أسراراً في appsettings أو Git. /health/live يفحص حياة الخدمة و/health/ready يفحص قاعدة البيانات والهجرات. الهجرات عبر --migrate أو أداة dotnet-ef المحلية (dotnet tool restore من backend).
CI يبني ويختبر الحل الحقيقي؛ لا ادعاء تأهيل Flutter قبل scaffold واختبار.
