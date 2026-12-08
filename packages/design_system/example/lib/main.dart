import 'package:daqeeqa_design_system/daqeeqa_design_system.dart';
import 'package:flutter/material.dart';
import 'package:widgetbook/widgetbook.dart';

void main() => runApp(const DaqWidgetbook());

class DaqWidgetbook extends StatelessWidget {
  const DaqWidgetbook({super.key});

  @override
  Widget build(BuildContext context) => Widgetbook.material(
    directories: [
      WidgetbookComponent(name: 'Catalog', useCases: [
        WidgetbookUseCase(name: 'RTL catalog', builder: (_) => Theme(data: daqTheme(), child: const DaqComponentCatalog())),
      ]),
      WidgetbookComponent(name: 'Button', useCases: [
        WidgetbookUseCase(name: 'Enabled', builder: (_) => preview(DaqPrimaryButton(label: 'متابعة', onPressed: () {}))),
        WidgetbookUseCase(name: 'Disabled', builder: (_) => preview(const DaqPrimaryButton(label: 'متابعة', onPressed: null))),
        WidgetbookUseCase(name: 'Busy', builder: (_) => preview(DaqPrimaryButton(label: 'متابعة', busy: true, onPressed: () {}))),
      ]),
      WidgetbookComponent(name: 'State panels', useCases: [
        for (final state in DaqState.values)
          WidgetbookUseCase(name: state.name, builder: (_) => preview(DaqStatePanel(state: state, title: switch(state) {
            DaqState.loading => 'جارٍ التحميل', DaqState.empty => 'لا توجد نتائج',
            DaqState.error => 'حدث خطأ', DaqState.offline => 'لا يوجد اتصال',
          }, onRetry: state == DaqState.error || state == DaqState.offline ? () {} : null))),
      ]),
      WidgetbookComponent(name: 'Map markers', useCases: [
        for (final kind in DaqMarkerKind.values)
          WidgetbookUseCase(name: kind.name, builder: (_) => preview(DaqMapMarker(kind: kind, label: switch(kind) {
            DaqMarkerKind.courier => 'الموصل', DaqMarkerKind.destination => 'الوجهة', DaqMarkerKind.restaurant => 'المطعم',
          }))),
      ]),
      WidgetbookComponent(name: 'Field', useCases: [
        WidgetbookUseCase(name: 'Input', builder: (_) => preview(const DaqField(label:'رقم الهاتف'))),
        WidgetbookUseCase(name: 'Validation error', builder: (_) => preview(const DaqField(label:'رقم الهاتف',error:'مطلوب'))),
      ]),
    ],
  );
}

Widget preview(Widget child) => Theme(
  data: daqTheme(),
  child: Directionality(textDirection: TextDirection.rtl,
    child: Material(color: DaqColors.background, child: Center(child: Padding(
      padding: const EdgeInsets.all(DaqSpace.lg),
      child: ConstrainedBox(constraints: const BoxConstraints(maxWidth: 360), child: child),
    )))),
);
