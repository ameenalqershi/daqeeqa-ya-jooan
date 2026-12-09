import 'package:flutter/material.dart';
import 'tokens.dart';

class DaqPrimaryButton extends StatelessWidget {
  const DaqPrimaryButton({super.key, required this.label, required this.onPressed, this.busy = false, this.busyLabel = 'جارٍ التنفيذ'});
  final String label, busyLabel;
  final VoidCallback? onPressed;
  final bool busy;
  @override
  Widget build(BuildContext context) => SizedBox(width: double.infinity,
    child: FilledButton(onPressed: busy ? null : onPressed,
      child: busy ? Row(mainAxisAlignment: MainAxisAlignment.center, children: [
        if (daqMotion(context) == Duration.zero) const Icon(Icons.hourglass_top, size: 18) else const SizedBox.square(dimension: 18, child: CircularProgressIndicator(strokeWidth: 2)),
        const SizedBox(width: DaqSpace.sm), Flexible(child: Text(busyLabel)),
      ]) : Text(label, textAlign: TextAlign.center)));
}

class DaqCard extends StatelessWidget {
  const DaqCard({super.key, required this.child, this.padding = const EdgeInsets.all(DaqSpace.lg)});
  final Widget child;
  final EdgeInsetsGeometry padding;
  @override
  Widget build(BuildContext context) => DecoratedBox(decoration: BoxDecoration(
    color: DaqColors.surface, border: Border.all(color: DaqColors.border),
    borderRadius: BorderRadius.circular(DaqRadius.card), boxShadow: DaqElevation.card),
    child: Padding(padding: padding, child: child));
}

enum DaqState { loading, empty, error, offline }

class DaqStatePanel extends StatelessWidget {
  const DaqStatePanel({super.key, required this.state, required this.title, this.message, this.retryLabel = 'إعادة المحاولة', this.onRetry});
  final DaqState state;
  final String title, retryLabel;
  final String? message;
  final VoidCallback? onRetry;
  @override
  Widget build(BuildContext context) {
    final icon = switch (state) {
      DaqState.loading => Icons.hourglass_top,
      DaqState.empty => Icons.inbox_outlined,
      DaqState.error => Icons.error_outline,
      DaqState.offline => Icons.wifi_off,
    };
    return Semantics(container: true, liveRegion: true, child: DaqCard(child: Column(
      mainAxisSize: MainAxisSize.min,
      children: [
        if (state == DaqState.loading && daqMotion(context) != Duration.zero)
          const SizedBox.square(dimension: 32, child: CircularProgressIndicator())
        else Icon(icon, color: DaqColors.primaryDark, size: 32),
        const SizedBox(height: DaqSpace.md),
        Text(title, style: Theme.of(context).textTheme.titleMedium, textAlign: TextAlign.center),
        if (message != null) ...[const SizedBox(height: DaqSpace.sm), Text(message!, textAlign: TextAlign.center)],
        if (onRetry != null && state != DaqState.loading) ...[
          const SizedBox(height: DaqSpace.lg), DaqPrimaryButton(label: retryLabel, onPressed: onRetry)
        ],
      ])));
  }
}

class DaqField extends StatelessWidget {
  const DaqField({super.key, required this.label, this.controller, this.error, this.keyboardType, this.onChanged});
  final String label;
  final String? error;
  final TextEditingController? controller;
  final TextInputType? keyboardType;
  final ValueChanged<String>? onChanged;
  @override
  Widget build(BuildContext context) => TextField(controller: controller, keyboardType: keyboardType,
    onChanged: onChanged, decoration: InputDecoration(labelText: label, errorText: error));
}

class DaqAnimatedContent extends StatelessWidget {
  const DaqAnimatedContent({super.key, required this.child});
  final Widget child;
  @override
  Widget build(BuildContext context) => AnimatedSwitcher(duration: daqMotion(context), child: child);
}
