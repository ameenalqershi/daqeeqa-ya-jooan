import 'package:daqeeqa_design_system/daqeeqa_design_system.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  setUpAll(() async {
    final loader = FontLoader('packages/daqeeqa_design_system/Cairo')
      ..addFont(rootBundle.load('assets/fonts/Cairo.ttf'));
    await loader.load();
    final icons = FontLoader("MaterialIcons")..addFont(rootBundle.load("fonts/MaterialIcons-Regular.otf"));
    await icons.load();
  });
  testWidgets('RTL component regression baseline, 390 x 844', (tester) async {
    tester.view.physicalSize = const Size(390, 844);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    const key = ValueKey('golden');
    await tester.pumpWidget(MaterialApp(
      theme: daqTheme(),
      home: RepaintBoundary(key: key,
        child: MediaQuery(data: const MediaQueryData(disableAnimations: true, size: Size(390,844)),
          child: const DaqComponentCatalog())),
    ));
    await tester.pumpAndSettle();
    await expectLater(find.byKey(key), matchesGoldenFile('goldens/catalog_rtl.png'));
  });
}
