import 'package:flutter/material.dart';

import '../../core/theme.dart';
import '../cart/cart_provider.dart';
import '../products/product_api.dart' show formatVnd;
import '../products/product_info.dart';
import 'scan_logic.dart';

enum ResultAction { retry, create, attach, addToCart }

/// A07: thẻ kết quả quét. `onAdd` nhận số lượng đã chọn khi bấm "Thêm vào giỏ".
class ResultSheet extends StatefulWidget {
  const ResultSheet({
    super.key,
    required this.result,
    required this.priceOnly,
    required this.canCreate,
    this.onAdd,
  });

  final LookupResult result;
  final bool priceOnly, canCreate;
  final void Function(int qty)? onAdd;

  @override
  State<ResultSheet> createState() => _ResultSheetState();
}

class _ResultSheetState extends State<ResultSheet> {
  int _qty = 1;

  @override
  Widget build(BuildContext context) {
    final cs = Theme.of(context).colorScheme;
    final r = widget.result;
    final priceOnly = widget.priceOnly, canCreate = widget.canCreate;
    Widget body;
    switch (r.kind) {
      case LookupKind.found:
        body = Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            ProductInfo(product: r.product!, offline: r.offline),
            if (r.offline) ...[
              const SizedBox(height: AppSpacing.sm),
              const Align(
                alignment: Alignment.centerLeft,
                child: Chip(
                  key: Key('offline_badge'),
                  label: Text('Giá offline'),
                ),
              ),
            ],
            if (r.product!.scaleAmount != null) ...[
              const SizedBox(height: AppSpacing.sm),
              const Align(
                alignment: Alignment.centerLeft,
                child: Chip(key: Key('scale_badge'), label: Text('Hàng cân')),
              ),
              Text(
                'Thành tiền theo tem: ${formatVnd(r.product!.scaleAmount!)}',
                key: const Key('scale_amount'),
                style: Theme.of(context).textTheme.titleLarge,
              ),
            ],
            if (!priceOnly && r.offline) ...[
              const SizedBox(height: AppSpacing.md),
              FilledButton(
                key: const Key('add_to_cart'),
                style: FilledButton.styleFrom(
                  minimumSize: const Size.fromHeight(56),
                ),
                onPressed: null,
                child: const Text('Cần kết nối mạng'),
              ),
            ] else if (!priceOnly && r.product!.scaleAmount != null) ...[
              const SizedBox(height: AppSpacing.md),
              FilledButton(
                key: const Key('add_to_cart'),
                style: FilledButton.styleFrom(
                  minimumSize: const Size.fromHeight(56),
                ),
                onPressed: () {
                  widget.onAdd?.call(1);
                  Navigator.pop(context, ResultAction.addToCart);
                },
                child: const Text('Thêm vào giỏ'),
              ),
            ] else if (!priceOnly && r.product!.scaleCode != null) ...[
              const SizedBox(height: AppSpacing.md),
              const FilledButton(
                key: Key('add_to_cart'),
                onPressed: null,
                child: Text('Quét tem cân'),
              ),
            ] else if (!priceOnly) ...[
              const SizedBox(height: AppSpacing.md),
              Row(
                children: [
                  IconButton(
                    key: const Key('qty_minus'),
                    icon: const Icon(Icons.remove_circle_outline),
                    onPressed: _qty > 1 ? () => setState(() => _qty--) : null,
                  ),
                  SizedBox(
                    width: 40,
                    child: Text(
                      '$_qty',
                      key: const Key('qty_value'),
                      textAlign: TextAlign.center,
                      style: Theme.of(context).textTheme.titleLarge,
                    ),
                  ),
                  IconButton(
                    key: const Key('qty_plus'),
                    icon: const Icon(Icons.add_circle_outline),
                    onPressed: _qty < maxQty
                        ? () => setState(() => _qty++)
                        : null,
                  ),
                  const SizedBox(width: AppSpacing.sm),
                  Expanded(
                    child: FilledButton(
                      key: const Key('add_to_cart'),
                      style: FilledButton.styleFrom(
                        minimumSize: const Size.fromHeight(56),
                      ),
                      onPressed: () {
                        widget.onAdd?.call(_qty);
                        Navigator.pop(context, ResultAction.addToCart);
                      },
                      child: const Text('Thêm vào giỏ'),
                    ),
                  ),
                ],
              ),
            ],
          ],
        );
      case LookupKind.notFound:
        body = Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Text(
              r.message,
              key: const Key('result_message'),
              style: Theme.of(context).textTheme.titleMedium,
            ),
            const SizedBox(height: AppSpacing.md),
            if (canCreate && !r.offline) ...[
              FilledButton(
                key: const Key('create_product'),
                onPressed: () => Navigator.pop(context, ResultAction.create),
                child: const Text('Tạo sản phẩm mới'),
              ),
              const SizedBox(height: AppSpacing.sm),
              OutlinedButton(
                key: const Key('attach_existing'),
                onPressed: () => Navigator.pop(context, ResultAction.attach),
                child: const Text('Gắn vào sản phẩm có sẵn'),
              ),
            ] else if (!r.offline)
              const Text('Báo chủ cửa hàng để thêm sản phẩm này.'),
          ],
        );
      case LookupKind.scaleError:
      case LookupKind.otherStore:
        body = Container(
          key: const Key('result_message'),
          padding: const EdgeInsets.all(AppSpacing.lg),
          decoration: BoxDecoration(
            color: cs.errorContainer,
            borderRadius: BorderRadius.circular(8),
          ),
          child: Text(
            r.message,
            style: TextStyle(color: cs.error, fontSize: 16),
          ),
        );
      case LookupKind.network:
      case LookupKind.error:
        body = Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Text(
              r.message,
              key: const Key('result_message'),
              style: Theme.of(context).textTheme.titleMedium,
            ),
            const SizedBox(height: AppSpacing.md),
            OutlinedButton(
              key: const Key('result_retry'),
              onPressed: () => Navigator.pop(context, ResultAction.retry),
              child: const Text('Thử lại'),
            ),
          ],
        );
    }
    return PopScope(
      canPop: false,
      onPopInvokedWithResult: (didPop, _) {
        if (!didPop) Navigator.pop(context);
      },
      child: SafeArea(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(AppSpacing.lg),
          child: body,
        ),
      ),
    );
  }
}
