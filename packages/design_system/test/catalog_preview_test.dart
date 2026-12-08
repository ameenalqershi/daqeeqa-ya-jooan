import 'dart:io';
import 'dart:ui' as ui;
import 'package:daqeeqa_design_system/daqeeqa_design_system.dart';
import 'package:flutter/material.dart';
import 'package:flutter/rendering.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  setUpAll(() async {
    final cairo = FontLoader("packages/daqeeqa_design_system/Cairo")..addFont(rootBundle.load("assets/fonts/Cairo.ttf"));
    final icons = FontLoader("MaterialIcons")..addFont(rootBundle.load("fonts/MaterialIcons-Regular.otf"));
    await cairo.load();
    await icons.load();
  });
  testWidgets('render component catalog preview for review', (tester) async {
    tester.view.physicalSize = const Size(390,844);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    const key = ValueKey('preview');
    await tester.pumpWidget(MaterialApp(theme:daqTheme(),home:RepaintBoundary(key:key,child:const MediaQuery(data:MediaQueryData(disableAnimations:true,size:Size(390,844)),child:DaqComponentCatalog()))));
    await tester.pump();
    final boundary = tester.renderObject<RenderRepaintBoundary>(find.byKey(key));
    final image = (await tester.runAsync(() => boundary.toImage(pixelRatio:1)))!;
    final data = await tester.runAsync(() => image.toByteData(format:ui.ImageByteFormat.png));
    expect(data, isNotNull);
    expect(image.width,390);
    expect(image.height,844);
    image.dispose();
    // Preview evidence, not an approved reference or a golden comparison.
    await tester.runAsync(() async {
      final file = File('build/visual-evidence/catalog.png');
      await file.parent.create(recursive:true);
      await file.writeAsBytes(data!.buffer.asUint8List());
    });
  });
}
