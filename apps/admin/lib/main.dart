import 'package:daqeeqa_design_system/daqeeqa_design_system.dart';
import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';

void main() => runApp(const DaqeeqaApp());

class DaqeeqaApp extends StatelessWidget {
  const DaqeeqaApp({super.key});

  @override
  Widget build(BuildContext context) => MaterialApp(
    debugShowCheckedModeBanner: false,
    title: 'دقيقة ياجوعان — الإدارة',
    theme: daqTheme(),
    locale: const Locale('ar'),
    supportedLocales: const [Locale('ar')],
    localizationsDelegates: GlobalMaterialLocalizations.delegates,
    home: Scaffold(
      appBar: AppBar(title: const Text('دقيقة ياجوعان')),
      body: const SafeArea(
        child: Padding(
          padding: EdgeInsets.all(DaqSpace.lg),
          child: DaqCard(child: Text('هيكل تطبيق الإدارة — مرحلة التأسيس')),
        ),
      ),
    ),
  );
}
