import 'package:flutter/material.dart';
import 'components.dart';
import 'map_marker.dart';
import 'tokens.dart';

/// Interactive component reference, not an application business screen.
class DaqComponentCatalog extends StatelessWidget {
  const DaqComponentCatalog({super.key});
  @override
  Widget build(BuildContext context) => Directionality(
    textDirection: TextDirection.rtl,
    child: Scaffold(appBar: AppBar(title: const Text('دقيقة ياجوعان')),
      body: ListView(padding: const EdgeInsets.all(DaqSpace.lg), children: [
        const DaqCard(child: Text('المكونات المشتركة')),
        const SizedBox(height: DaqSpace.lg),
        DaqPrimaryButton(label: 'متابعة', onPressed: () {}),
        const SizedBox(height: DaqSpace.md),
        const DaqField(label: 'رقم الهاتف', keyboardType: TextInputType.phone),
        const SizedBox(height: DaqSpace.lg),
        const Row(mainAxisAlignment: MainAxisAlignment.spaceEvenly, children: [
          DaqMapMarker(kind: DaqMarkerKind.courier, label: 'الموصل'),
          DaqMapMarker(kind: DaqMarkerKind.destination, label: 'الوجهة'),
          DaqMapMarker(kind: DaqMarkerKind.restaurant, label: 'المطعم'),
        ]),
        for (final state in DaqState.values) ...[
          const SizedBox(height: DaqSpace.lg),
          DaqStatePanel(state: state, title: switch(state) {
            DaqState.loading => 'جارٍ التحميل',
            DaqState.empty => 'لا توجد نتائج',
            DaqState.error => 'حدث خطأ',
            DaqState.offline => 'لا يوجد اتصال',
          }, onRetry: state == DaqState.error || state == DaqState.offline ? () {} : null),
        ],
      ])));
}
