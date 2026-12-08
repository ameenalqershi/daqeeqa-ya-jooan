# البورتال الإداري — A01–A34
Flutter/Dart/Riverpod، Android/iOS؛ وكيل UI مستقل. راجع FND-05/FND-07 وdocs/design-handoff.md. لا منطق أعمال محلي؛ استخدام packages/api_client المولّد. هذا المجلد حجز معماري وليس تطبيقاً منفذاً. لا يبدأ التطوير قبل اعتماد العقد والتصميم.

## FND-07 bootstrap
Flutter Android/iOS scaffold imports the shared design system and API client. Only a foundation shell, not a Figma business screen. Native default icons are temporary. Role-specific screens are owned by subsequent app tasks. Android debug CI required; iOS signing and release not included.
