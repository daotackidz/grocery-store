import 'package:flutter/material.dart';
import 'product_image.dart';

import '../../core/models.dart';
import '../../core/theme.dart';
import 'approval_badge.dart';
import 'product_api.dart';

/// Khối thông tin sản phẩm dùng cho thẻ kết quả quét (A07) và chi tiết (A11b).
class ProductInfo extends StatelessWidget {
  const ProductInfo({
    super.key,
    required this.product,
    this.offline = false,
    this.expiryLabel = 'HSD',
  });
  final Product product;

  /// A07 dùng "HSD", chi tiết A11b dùng "Hạn sử dụng".
  final String expiryLabel;

  /// Dữ liệu offline: không có tồn nên ẩn dòng tồn.
  final bool offline;

  @override
  Widget build(BuildContext context) {
    final t = Theme.of(context).textTheme;
    final cs = Theme.of(context).colorScheme;
    final sem = Theme.of(context).extension<AppSemanticColors>()!;
    final p = product;
    final low = p.trackStock && p.stockQty <= 5;
    final out = p.trackStock && p.stockQty <= 0;
    final info = Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(p.name, key: const Key('product_name'), style: t.titleLarge),
        if (p.approvalStatus == 'Pending') ...[
          const SizedBox(height: AppSpacing.sm),
          const Align(
            alignment: Alignment.centerLeft,
            child: ApprovalBadge(status: 'Pending'),
          ),
        ],
        const SizedBox(height: AppSpacing.sm),
        Row(
          crossAxisAlignment: CrossAxisAlignment.baseline,
          textBaseline: TextBaseline.alphabetic,
          children: [
            Flexible(
              child: Text(
                formatVnd(p.salePrice),
                key: const Key('product_price'),
                style: t.headlineMedium?.copyWith(
                  fontWeight: FontWeight.w700,
                  fontFeatures: const [FontFeature.tabularFigures()],
                ),
              ),
            ),
            const SizedBox(width: AppSpacing.sm),
            Text('/ ${p.unitName}', style: t.bodyLarge),
          ],
        ),
        const SizedBox(height: AppSpacing.sm),
        Text(
          'Mã ${p.code}${p.barcode == null ? '' : ' · ${p.barcode}'}${p.categoryName.isEmpty ? '' : ' · ${p.categoryName}'}',
          style: t.bodyMedium?.copyWith(color: cs.onSurfaceVariant),
        ),
        if (formatExpiry(p.expiryDate) != null) ...[
          const SizedBox(height: AppSpacing.xs),
          Text(
            '$expiryLabel: ${formatExpiry(p.expiryDate)}',
            key: const Key('product_expiry'),
            style: t.bodyMedium?.copyWith(color: cs.onSurfaceVariant),
          ),
        ],
        const SizedBox(height: AppSpacing.sm),
        if (offline)
          const SizedBox.shrink()
        else if (!p.trackStock)
          Text('Không theo dõi tồn', style: t.bodyMedium)
        else
          Container(
            key: const Key('product_stock'),
            padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 4),
            decoration: BoxDecoration(
              color: out
                  ? cs.errorContainer
                  : (low ? sem.warningBg : sem.successBg),
              borderRadius: BorderRadius.circular(6),
            ),
            child: Text(
              out
                  ? 'Hết hàng (tồn ${p.stockQty})'
                  : (low ? 'Tồn còn ${p.stockQty}' : 'Tồn ${p.stockQty}'),
              style: TextStyle(
                color: out ? cs.error : (low ? sem.warning : sem.success),
              ),
            ),
          ),
        if (p.costPrice != null) ...[
          const SizedBox(height: AppSpacing.sm),
          Text(
            'Giá nhập ${formatVnd(p.costPrice!)}',
            key: const Key('product_cost'),
            style: t.bodyMedium?.copyWith(color: cs.onSurfaceVariant),
          ),
        ],
      ],
    );
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        ProductImage(
          url: p.thumbUrl,
          size: 72,
          productId: p.id,
          unavailable: p.imageUnavailable,
        ),
        const SizedBox(width: AppSpacing.md),
        Expanded(child: info),
      ],
    );
  }
}
