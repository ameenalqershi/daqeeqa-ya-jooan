# Shared Flutter design system
Flutter 3.44.0 / Dart 3.12.0 pinned in Quality Gates. Native Cairo font from Google Fonts with SIL OFL and recorded source revision in assets/fonts; components are RTL compatible, palette values verified from original Figma export. Host applications use daqTheme() and Arabic locale. Spacing, radius, elevation and hand-drawn map marker vectors are initial engineering decisions, not measured Figma layer values.
## Local qualification
```sh
flutter pub get
flutter analyze --fatal-infos
flutter test
cd example
flutter pub get
flutter analyze --fatal-infos
flutter test
flutter build web --no-wasm-dry-run
```
Run the internal Widgetbook using `flutter run -d chrome` from example. Five groups cover catalog, button, field, state panels, and map markers (13 use cases). The actual component golden at test/goldens/catalog_rtl.png is compared on pinned Flutter/Linux with Cairo and MaterialIcons loaded; review intentional changes before regenerating. It is a regression baseline for components, not proof of pixel-perfect equivalence with the 86 Figma screens. CI uploads rendered component evidence and built Widgetbook.
## Consumers
apps/customer, apps/courier and apps/admin are Android/iOS bootstrap projects importing this package and the shared generated API client. Their smoke tests check Arabic RTL, shared theme and contract decoding. Business screens, native final launcher icons, iOS qualification and real map integration remain subsequent tasks.
