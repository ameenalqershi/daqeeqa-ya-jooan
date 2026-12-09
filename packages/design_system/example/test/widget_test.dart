import 'package:daqeeqa_widgetbook/main.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:widgetbook/widgetbook.dart';

void main() {
  testWidgets('Widgetbook opens with all five component groups', (tester) async {
    await tester.pumpWidget(const DaqWidgetbook());
    await tester.pump();
    final book = tester.widget<Widgetbook>(find.byType(Widgetbook));
    expect(book.directories.map((d) => d.name), containsAll(['Catalog','Button','State panels','Map markers','Field']));
    expect(tester.takeException(), isNull);
  });
}
