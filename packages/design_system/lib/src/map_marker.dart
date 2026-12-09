import 'package:flutter/material.dart';
import 'tokens.dart';

enum DaqMarkerKind { courier, destination, restaurant }

/// Native vector marker, independent of the map provider. Illustrative rather
/// than an extracted Figma asset. Its label is available to assistive technology.
class DaqMapMarker extends StatelessWidget {
  const DaqMapMarker({super.key, required this.kind, required this.label, this.size = 48});
  final DaqMarkerKind kind;
  final String label;
  final double size;
  @override
  Widget build(BuildContext context) => Semantics(label: label, image: true,
    child: SizedBox.square(dimension: size, child: CustomPaint(painter: _MarkerPainter(kind))));
}
class _MarkerPainter extends CustomPainter {
  const _MarkerPainter(this.kind);
  final DaqMarkerKind kind;
  @override
  void paint(Canvas canvas, Size size) {
    canvas.save();
    canvas.scale(size.width / 48, size.height / 48);
    final p = Paint()..isAntiAlias = true;
    void circle(double x,double y,double r,Color c) { canvas.drawCircle(Offset(x,y),r,p..color=c); }
    void line(double x1,double y1,double x2,double y2,Color c,double w) {
      canvas.drawLine(Offset(x1,y1),Offset(x2,y2),p..color=c..strokeWidth=w..strokeCap=StrokeCap.round);
    }
    final pin = Path()..moveTo(24,47)..lineTo(13,32)..lineTo(35,32)..close();
    canvas.drawPath(pin,p..color=DaqColors.primaryDark);
    circle(24,21,20,DaqColors.primaryDark);
    circle(24,21,17,DaqColors.surface);
    switch(kind) {
      case DaqMarkerKind.courier:
        circle(13,29,5,DaqColors.ink); circle(35,29,5,DaqColors.ink);
        circle(13,29,2,DaqColors.surface); circle(35,29,2,DaqColors.surface);
        line(13,29,22,20,DaqColors.primary,4); line(22,20,35,29,DaqColors.primary,4);
        line(21,20,29,20,DaqColors.ink,3); line(30,19,35,29,DaqColors.ink,3);
        circle(23,11,4,const Color(0xFFF5B38A));
        line(22,15,26,21,DaqColors.primaryDark,5); line(26,18,32,17,DaqColors.ink,2);
        line(26,21,20,27,DaqColors.ink,3);
      case DaqMarkerKind.destination:
        circle(24,21,10,DaqColors.primary);
        circle(24,21,5,DaqColors.surface);
        circle(24,21,2,DaqColors.primaryDark);
      case DaqMarkerKind.restaurant:
        line(17,11,17,30,DaqColors.ink,3); line(13,11,13,18,DaqColors.ink,2);
        line(21,11,21,18,DaqColors.ink,2); line(13,18,21,18,DaqColors.ink,2);
        line(29,11,29,30,DaqColors.primaryDark,3); line(29,11,33,21,DaqColors.primaryDark,3);
    }
    canvas.restore();
  }
  @override
  bool shouldRepaint(covariant _MarkerPainter oldDelegate) => oldDelegate.kind != kind;
}
