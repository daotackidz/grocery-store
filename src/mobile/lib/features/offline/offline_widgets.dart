import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/theme.dart';
import 'catalog_controller.dart';
import 'offline_lookup.dart';
import 'offline_state.dart';

/// Trạng thái dữ liệu offline hiện tại; null khi đang online.
final offlineAgeProvider = Provider<OfflineAge?>((ref) {
  if (!ref.watch(offlineProvider)) return null;
  final at = ref.watch(catalogProvider.select((s) => s.syncedAt));
  if (at == null) return null;
  return offlineAge(at, ref.read(clockProvider)());
});

/// A04c / A04d: dải trạng thái dữ liệu, cao 36.
class OfflineBanner extends ConsumerWidget {
  const OfflineBanner({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final age = ref.watch(offlineAgeProvider);
    final at = ref.watch(catalogProvider.select((s) => s.syncedAt));
    if (age == null || age == OfflineAge.blocked || at == null) {
      return const SizedBox.shrink();
    }
    final stale = age == OfflineAge.stale;
    final sem = Theme.of(context).extension<AppSemanticColors>()!;
    final cs = Theme.of(context).colorScheme;
    final fg = stale ? sem.warning : cs.onSurface;
    return Container(
      key: Key(stale ? 'offline_banner_stale' : 'offline_banner'),
      height: 36,
      width: double.infinity,
      color: stale ? sem.warningBg : const Color(0xFFEFE6DD),
      padding: const EdgeInsets.symmetric(horizontal: AppSpacing.lg),
      child: Row(
        children: [
          Icon(Icons.cloud_off_outlined, size: 18, color: fg),
          const SizedBox(width: AppSpacing.sm),
          Expanded(
            child: Text(
              stale
                  ? 'Giá có thể đã cũ (cập nhật lúc ${formatClockDate(at)})'
                  : 'Đang offline, giá cập nhật lúc ${formatClock(at)}',
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              style: TextStyle(color: fg, fontSize: 14),
            ),
          ),
        ],
      ),
    );
  }
}

/// A04e: dữ liệu offline quá 7 ngày, chặn quét.
class OfflineBlockedOverlay extends ConsumerWidget {
  const OfflineBlockedOverlay({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    return Container(
      key: const Key('offline_blocked'),
      color: Colors.black.withValues(alpha: 0.75),
      padding: const EdgeInsets.all(AppSpacing.xl),
      alignment: Alignment.center,
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          const Icon(Icons.cloud_off_outlined, color: Colors.white, size: 48),
          const SizedBox(height: AppSpacing.md),
          const Text(
            offlineBlockedMessage,
            textAlign: TextAlign.center,
            style: TextStyle(color: Colors.white, fontSize: 16),
          ),
          const SizedBox(height: AppSpacing.lg),
          FilledButton(
            key: const Key('offline_retry'),
            style: FilledButton.styleFrom(minimumSize: const Size(160, 56)),
            onPressed: () async {
              final messenger = ScaffoldMessenger.of(context);
              final ok = await ref.read(offlineProvider.notifier).probe();
              if (!ok) {
                messenger.showSnackBar(
                  const SnackBar(content: Text('Vẫn chưa có kết nối mạng')),
                );
              }
            },
            child: const Text('Thử lại'),
          ),
        ],
      ),
    );
  }
}
