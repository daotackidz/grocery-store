import 'package:flutter/material.dart';

import '../../core/theme.dart';

/// Badge trạng thái duyệt (UC-29); `Approved` chỉ hiện ở A15.
class ApprovalBadge extends StatelessWidget {
  const ApprovalBadge({super.key, required this.status});
  final String? status;

  @override
  Widget build(BuildContext context) {
    final cs = Theme.of(context).colorScheme;
    final sem = Theme.of(context).extension<AppSemanticColors>()!;
    final (label, bg, fg) = switch (status) {
      'Pending' => ('Chờ duyệt', sem.warningBg, sem.warning),
      'Approved' => ('Đã duyệt', sem.successBg, sem.success),
      'Rejected' => ('Bị từ chối', cs.errorContainer, cs.error),
      _ => ('', Colors.transparent, Colors.transparent),
    };
    if (label.isEmpty) return const SizedBox.shrink();
    return Container(
      key: Key('badge_${status!.toLowerCase()}'),
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 2),
      decoration: BoxDecoration(
        color: bg,
        borderRadius: BorderRadius.circular(6),
      ),
      child: Text(
        label,
        style: TextStyle(color: fg, fontSize: 12, fontWeight: FontWeight.w600),
      ),
    );
  }
}
