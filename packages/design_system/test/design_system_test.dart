import 'package:daqeeqa_design_system/daqeeqa_design_system.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

Widget host(Widget child, {bool reduceMotion = false, double scale = 1}) => MaterialApp(
  theme: daqTheme(),
  home: MediaQuery(data: MediaQueryData(disableAnimations: reduceMotion, textScaler: TextScaler.linear(scale)),
    child: Directionality(textDirection: TextDirection.rtl, child: Scaffold(body: Center(child: child)))),
);

void main() {
  test('palette and theme match declared tokens', () {
    expect(DaqColors.primary, const Color(0xFF07A9D6));
    expect(DaqColors.background, const Color(0xFFF5F8FA));
    expect(DaqColors.ink, const Color(0xFF252A30));
    expect(daqTheme().scaffoldBackgroundColor, DaqColors.background);
    final a = DaqColors.primaryDark.computeLuminance();
    final b = DaqColors.surface.computeLuminance();
    expect((b + 0.05) / (a + 0.05), greaterThanOrEqualTo(4.5));
  });
  testWidgets('button responds once and busy disables it', (tester) async {
    var count = 0;
    await tester.pumpWidget(host(DaqPrimaryButton(label:'متابعة', onPressed: () => count++)));
    expect(tester.getSize(find.byType(FilledButton)).height, greaterThanOrEqualTo(48));
    await tester.tap(find.byType(FilledButton));
    expect(count, 1);
    await tester.pumpWidget(host(DaqPrimaryButton(label:'متابعة', busy:true, onPressed: () => count++), reduceMotion:true));
    expect(tester.widget<FilledButton>(find.byType(FilledButton)).onPressed, isNull);
    await tester.tap(find.byType(FilledButton));
    expect(count, 1);
  });
  testWidgets('offline retry and large RTL text', (tester) async {
    var retries = 0;
    await tester.pumpWidget(host(DaqStatePanel(state:DaqState.offline, title:'لا يوجد اتصال', message:'تحقق من الشبكة', onRetry: () => retries++), scale:2));
    expect(find.text('لا يوجد اتصال'), findsOneWidget);
    await tester.tap(find.text('إعادة المحاولة'));
    expect(retries,1);
    expect(tester.takeException(), isNull);
  });
  testWidgets('reduced motion avoids perpetual loading animation', (tester) async {
    await tester.pumpWidget(host(const DaqStatePanel(state:DaqState.loading, title:'جارٍ التحميل'), reduceMotion:true));
    expect(find.byType(CircularProgressIndicator), findsNothing);
    await tester.pumpWidget(host(const DaqAnimatedContent(child:Text('نص')), reduceMotion:true));
    expect(tester.widget<AnimatedSwitcher>(find.byType(AnimatedSwitcher)).duration, Duration.zero);
  });
  testWidgets('marker labels accessible and variants paint', (tester) async {
    final semantics = tester.ensureSemantics();
    addTearDown(semantics.dispose);
    await tester.pumpWidget(host(const Row(mainAxisAlignment:MainAxisAlignment.center, children:[
      DaqMapMarker(kind:DaqMarkerKind.courier,label:'الموصل'),
      DaqMapMarker(kind:DaqMarkerKind.destination,label:'الوجهة'),
      DaqMapMarker(kind:DaqMarkerKind.restaurant,label:'المطعم'),
    ])));
    expect(find.bySemanticsLabel('الموصل'), findsOneWidget);
    expect(find.bySemanticsLabel('الوجهة'), findsOneWidget);
    expect(find.bySemanticsLabel('المطعم'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });
  testWidgets('field forwards text and error', (tester) async {
    String? value;
    await tester.pumpWidget(host(DaqField(label:'رقم الهاتف',error:'مطلوب', onChanged:(v)=>value=v)));
    expect(find.text('مطلوب'), findsOneWidget);
    await tester.enterText(find.byType(TextField),'123');
    expect(value,'123');
  });
  testWidgets('catalog renders at mobile viewport', (tester) async {
    tester.view.physicalSize = const Size(390,844);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    await tester.pumpWidget(MaterialApp(theme:daqTheme(),home:const DaqComponentCatalog()));
    expect(find.text('دقيقة ياجوعان'),findsOneWidget);
    expect(tester.takeException(),isNull);
  });
}
