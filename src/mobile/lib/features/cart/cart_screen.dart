import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import '../products/product_image.dart';

import '../../core/theme.dart';
import '../products/product_api.dart';
import '../offline/offline_state.dart';
import 'cart_provider.dart';

/// Hỏi xác nhận trước khi xóa giỏ (đăng xuất, đổi cửa hàng). Giỏ trống thì cho qua.
Future<bool> confirmDiscardCart(
  BuildContext context,
  WidgetRef ref,
  String message,
) async {
  if (ref.read(cartProvider).isEmpty) return true;
  final ok = await showDialog<bool>(
    context: context,
    builder: (ctx) => AlertDialog(
      key: const Key('cart_discard_dialog'),
      title: const Text('Giỏ hàng sẽ bị xóa'),
      content: Text(message),
      actions: [
        TextButton(
          key: const Key('cart_discard_cancel'),
          onPressed: () => Navigator.pop(ctx, false),
          child: const Text('Hủy'),
        ),
        FilledButton(
          key: const Key('cart_discard_ok'),
          onPressed: () => Navigator.pop(ctx, true),
          child: const Text('Đồng ý'),
        ),
      ],
    ),
  );
  return ok == true;
}

/// A08: giỏ hàng.
class CartScreen extends ConsumerStatefulWidget {
  const CartScreen({super.key});

  @override
  ConsumerState<CartScreen> createState() => _CartScreenState();
}

class _CartScreenState extends ConsumerState<CartScreen> {
  // Chặn mở chồng nhiều hộp hỏi xóa khi bấm nhanh trước khi route kịp dựng.
  bool _confirming = false;

  @override
  void initState() {
    super.initState();
    // Vào giỏ lúc đã mất mạng mà app chưa biết: kiểm tra để vô hiệu "Thanh toán".
    if (!ref.read(cartProvider).isEmpty) {
      Future.microtask(() => ref.read(offlineProvider.notifier).probe());
    }
  }

  Future<void> _confirmRemove(CartLine l) async {
    if (_confirming) return;
    _confirming = true;
    final ok = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        key: const Key('remove_dialog'),
        title: const Text('Xóa món khỏi giỏ?'),
        content: Text(l.name),
        actions: [
          TextButton(
            key: const Key('remove_cancel'),
            onPressed: () => Navigator.pop(ctx, false),
            child: const Text('Hủy'),
          ),
          FilledButton(
            key: const Key('remove_confirm'),
            onPressed: () => Navigator.pop(ctx, true),
            child: const Text('Xóa'),
          ),
        ],
      ),
    );
    _confirming = false;
    if (ok == true) ref.read(cartProvider.notifier).removeLine(l);
  }

  /// Trả true nếu ô nhập cần về lại số lượng cũ.
  Future<bool> _commitQty(CartLine l, String text) async {
    final v = int.tryParse(text.trim());
    if (v == null || v <= 0) {
      await _confirmRemove(l);
      return true;
    }
    if (v > maxQty) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          key: Key('qty_error'),
          content: Text('Số lượng tối đa 9999'),
        ),
      );
      return true;
    }
    ref.read(cartProvider.notifier).setQty(l.productId, v);
    return false;
  }

  @override
  Widget build(BuildContext context) {
    final cart = ref.watch(cartProvider);
    final notifier = ref.read(cartProvider.notifier);
    final sem = Theme.of(context).extension<AppSemanticColors>();
    return Scaffold(
      appBar: AppBar(
        title: const Text('Giỏ hàng'),
        actions: [
          TextButton(
            key: const Key('cart_clear'),
            onPressed: cart.isEmpty
                ? null
                : () async {
                    if (await confirmDiscardCart(
                      context,
                      ref,
                      'Xóa toàn bộ món trong giỏ?',
                    )) {
                      notifier.clear();
                    }
                  },
            child: const Text('Xóa giỏ'),
          ),
        ],
      ),
      body: cart.isEmpty
          ? const Center(
              key: Key('cart_empty'),
              child: Text('Chưa có món nào. Quét mã để thêm.'),
            )
          : ListView(
              children: [
                for (final l in cart.lines)
                  Dismissible(
                    key: Key(
                      l.isScale
                          ? 'cart_line_scale_${l.lineId}'
                          : 'cart_line_${l.productId}',
                    ),
                    direction: DismissDirection.endToStart,
                    background: Container(
                      color: Theme.of(context).colorScheme.errorContainer,
                      alignment: Alignment.centerRight,
                      padding: const EdgeInsets.only(right: AppSpacing.lg),
                      child: const Icon(Icons.delete_outline),
                    ),
                    onDismissed: (_) => notifier.removeLine(l),
                    child: Padding(
                      padding: const EdgeInsets.symmetric(
                        horizontal: AppSpacing.lg,
                        vertical: AppSpacing.sm,
                      ),
                      child: Row(
                        children: [
                          ProductImage(url: l.thumbUrl, productId: l.productId),
                          const SizedBox(width: AppSpacing.md),
                          Expanded(
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Text(l.name),
                                if (l.isScale)
                                  const Text(
                                    'Hàng cân',
                                    key: Key('scale_label'),
                                  )
                                else
                                  Text('${formatVnd(l.price)} / ${l.unitName}'),
                                if (l.overStock)
                                  Text(
                                    'Tồn còn ${l.stockQty}',
                                    key: Key('stock_warn_${l.productId}'),
                                    style: TextStyle(color: sem?.warning),
                                  ),
                              ],
                            ),
                          ),
                          Column(
                            crossAxisAlignment: CrossAxisAlignment.end,
                            children: [
                              if (l.isScale)
                                IconButton(
                                  key: Key('remove_scale_${l.lineId}'),
                                  icon: const Icon(Icons.delete_outline),
                                  onPressed: () => _confirmRemove(l),
                                )
                              else
                                Row(
                                  mainAxisSize: MainAxisSize.min,
                                  children: [
                                    IconButton(
                                      key: Key('minus_${l.productId}'),
                                      icon: const Icon(
                                        Icons.remove_circle_outline,
                                      ),
                                      onPressed: l.qty > 1
                                          ? () => notifier.setQty(
                                              l.productId,
                                              l.qty - 1,
                                            )
                                          : () => _confirmRemove(l),
                                    ),
                                    _QtyField(
                                      key: Key('qty_${l.productId}'),
                                      qty: l.qty,
                                      onCommit: (t) => _commitQty(l, t),
                                    ),
                                    IconButton(
                                      key: Key('plus_${l.productId}'),
                                      icon: const Icon(
                                        Icons.add_circle_outline,
                                      ),
                                      onPressed: l.qty < maxQty
                                          ? () => notifier.setQty(
                                              l.productId,
                                              l.qty + 1,
                                            )
                                          : null,
                                    ),
                                  ],
                                ),
                              Text(formatVnd(l.amount)),
                            ],
                          ),
                        ],
                      ),
                    ),
                  ),
              ],
            ),
      bottomNavigationBar: SafeArea(
        child: Padding(
          padding: const EdgeInsets.all(AppSpacing.lg),
          child: Row(
            children: [
              Expanded(
                child: Text(
                  'Tổng: ${formatVnd(cart.total)}',
                  key: const Key('cart_total'),
                  style: Theme.of(context).textTheme.titleLarge,
                ),
              ),
              FilledButton(
                key: const Key('cart_checkout'),
                style: FilledButton.styleFrom(minimumSize: const Size(0, 56)),
                onPressed: cart.isEmpty || ref.watch(offlineProvider)
                    ? null
                    : () => context.push('/checkout'),
                child: Text(
                  ref.watch(offlineProvider)
                      ? 'Cần kết nối mạng'
                      : 'Thanh toán',
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _QtyField extends StatefulWidget {
  const _QtyField({super.key, required this.qty, required this.onCommit});
  final int qty;
  final Future<bool> Function(String text) onCommit;

  @override
  State<_QtyField> createState() => _QtyFieldState();
}

class _QtyFieldState extends State<_QtyField> {
  late final _c = TextEditingController(text: '${widget.qty}');
  final _focus = FocusNode();

  @override
  void initState() {
    super.initState();
    _focus.addListener(() {
      if (!_focus.hasFocus) _commit();
    });
  }

  @override
  void didUpdateWidget(_QtyField old) {
    super.didUpdateWidget(old);
    if (old.qty != widget.qty && int.tryParse(_c.text) != widget.qty) {
      _c.text = '${widget.qty}';
    }
  }

  Future<void> _commit() async {
    final text = _c.text;
    if (text == '${widget.qty}') return;
    final revert = await widget.onCommit(text);
    if (revert && mounted) _c.text = '${widget.qty}';
  }

  @override
  void dispose() {
    _focus.dispose();
    _c.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => SizedBox(
    width: 52,
    child: TextField(
      controller: _c,
      focusNode: _focus,
      keyboardType: TextInputType.number,
      textAlign: TextAlign.center,
      inputFormatters: [FilteringTextInputFormatter.digitsOnly],
      decoration: const InputDecoration(
        isDense: true,
        contentPadding: EdgeInsets.symmetric(vertical: 8, horizontal: 4),
      ),
      onSubmitted: (_) => _commit(),
    ),
  );
}
