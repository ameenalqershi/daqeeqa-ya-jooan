import 'package:daqeeqa_api_client/daqeeqa_api_client.dart';
import 'package:daqeeqa_design_system/daqeeqa_design_system.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:customer/main.dart';

void main() {
  testWidgets('foundation imports shared theme, RTL and generated contract', (tester) async {
    await tester.pumpWidget(const DaqeeqaApp());
    await tester.pumpAndSettle();
    expect(find.text('هيكل تطبيق العميل — مرحلة التأسيس'), findsOneWidget);
    final context = tester.element(find.byType(DaqCard));
    expect(Directionality.of(context), TextDirection.rtl);
    expect(Theme.of(context).scaffoldBackgroundColor, DaqColors.background);
    final info = SystemInfo.fromJson({'service': 'daqeeqa', 'apiVersion': 'v1'});
    expect(info.apiVersion, 'v1');
  });
}
