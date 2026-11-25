import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../core/api_client.dart';
import '../../core/theme.dart';
import '../cart/cart_provider.dart';
import '../products/product_api.dart';
import 'checkout_api.dart';
import 'checkout_logic.dart';

/// A09: thanh toán.
class CheckoutScreen extends ConsumerStatefulWidget {
  const CheckoutScreen({super.key});

  @override
  ConsumerState<CheckoutScreen> createState() => _CheckoutScreenState();
}

class _CheckoutScreenState extends ConsumerState<CheckoutScreen> {
  final _received = TextEditingController();
  final _requestId = RequestIdHolder();
  bool _cash = true, _busy = false;
  String? _error;

  @override
  void dispose() {
    _received.dispose();
    super.dispose();
  }

  num? get _receivedValue => num.tryParse(_received.text.trim());

  Future<void> _dialog(String title, String body, {String ok = 'Đồng ý'}) =>
      showDialog<void>(
        context: context,
        barrierDismissible: false,
        builder: (ctx) => AlertDialog(
          key: const Key('checkout_dialog'),
          title: Text(title),
          content: Text(body),
          actions: [
            FilledButton(
              key: const Key('checkout_dialog_ok'),
              onPressed: () => Navigator.pop(ctx),
              child: Text(ok),
            ),
          ],
        ),
      );

  Future<void> _submit() async {
    if (_busy) return;
    final cart = ref.read(cartProvider);
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final inv = await ref
          .read(invoiceApiProvider)
          .create(
            clientRequestId: _requestId.current,
            cash: _cash,
            cashReceived: _receivedValue,
            lines: cart.lines,
          );
      _requestId.reset();
      await ref.read(cartProvider.notifier).clear();
      if (mounted) context.go('/checkout/success', extra: inv);
    } on ApiException catch (e) {
      if (!mounted) return;
      setState(() => _busy = false);
      if (e.code == 'PRICE_CHANGED') {
        await _onPriceChanged(e, cart);
      } else if (e.code == 'PRODUCT_UNAVAILABLE') {
        await _onUnavailable(e, cart);
      } else {
        setState(() => _error = friendlyError(e));
      }
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _onPriceChanged(ApiException e, CartState cart) async {
    final changes = parsePriceChanges(e.details);
    final names = {for (final l in cart.lines) l.productId: l.name};
    final accept = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        key: const Key('checkout_dialog'),
        title: const Text('Giá đã thay đổi'),
        content: Text(
          [
            for (final c in changes)
              '${names[c.productId] ?? 'Sản phẩm ${c.productId}'}: '
                  '${formatVnd(c.oldPrice)} -> ${formatVnd(c.newPrice)}',
          ].join('\n'),
        ),
        actions: [
          TextButton(
            key: const Key('checkout_dialog_decline'),
            onPressed: () => Navigator.pop(ctx, false),
            child: const Text('Không đồng ý'),
          ),
          FilledButton(
            key: const Key('checkout_dialog_ok'),
            onPressed: () => Navigator.pop(ctx, true),
            child: const Text('Xác nhận giá mới'),
          ),
        ],
      ),
    );
    if (accept != true || !mounted) return;
    ref.read(cartProvider.notifier).applyPrices({
      for (final c in changes) c.productId: c.newPrice,
    });
    _requestId.reset();
    if (_cash && !cashEnough(ref.read(cartProvider).total, _receivedValue)) {
      return;
    }
    await _submit();
  }

  Future<void> _onUnavailable(ApiException e, CartState cart) async {
    final ids = parseUnavailableIds(e.errorLists['productId']);
    final names = [
      for (final l in cart.lines)
        if (ids.contains(l.productId)) l.name,
    ];
    await _dialog(
      'Có món không còn bán',
      '${names.join('\n')}\n\nCác món này sẽ được bỏ khỏi giỏ.',
      ok: 'Bỏ khỏi giỏ',
    );
    ref.read(cartProvider.notifier).removeMany(ids);
    _requestId.reset();
    if (mounted && ref.read(cartProvider).isEmpty) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          key: Key('checkout_cart_empty'),
          content: Text('Giỏ hàng đã trống, quét món khác để bán'),
        ),
      );
      context.go('/sell');
    }
  }

  @override
  Widget build(BuildContext context) {
    final cart = ref.watch(cartProvider);
    final total = cart.total;
    final theme = Theme.of(context);
    final sem = theme.extension<AppSemanticColors>();
    final received = _receivedValue;
    final enough = !_cash || cashEnough(total, received);
    return Scaffold(
      appBar: AppBar(title: const Text('Thanh toán')),
      body: ListView(
        padding: const EdgeInsets.all(AppSpacing.lg),
        children: [
          Text(
            formatVnd(total),
            key: const Key('checkout_total'),
            textAlign: TextAlign.center,
            style: theme.textTheme.displaySmall?.copyWith(
              fontWeight: FontWeight.bold,
            ),
          ),
          const SizedBox(height: AppSpacing.lg),
          SegmentedButton<bool>(
            key: const Key('pay_method'),
            segments: const [
              ButtonSegment(
                value: true,
                label: Text('Tiền mặt', key: Key('pay_cash')),
              ),
              ButtonSegment(
                value: false,
                label: Text('Chuyển khoản', key: Key('pay_transfer')),
              ),
            ],
            selected: {_cash},
            onSelectionChanged: (s) => setState(() => _cash = s.first),
          ),
          const SizedBox(height: AppSpacing.lg),
          if (_cash) ...[
            TextField(
              key: const Key('cash_received'),
              controller: _received,
              keyboardType: TextInputType.number,
              inputFormatters: [FilteringTextInputFormatter.digitsOnly],
              decoration: const InputDecoration(
                labelText: 'Khách đưa',
                hintText: 'VD: 100.000',
              ),
              onChanged: (_) => setState(() {}),
            ),
            const SizedBox(height: AppSpacing.sm),
            Wrap(
              spacing: AppSpacing.sm,
              children: [
                for (final v in cashSuggestions(total))
                  ActionChip(
                    key: Key('suggest_${v.round()}'),
                    label: Text(v == total ? 'Đủ tiền' : formatVnd(v)),
                    onPressed: () =>
                        setState(() => _received.text = '${v.round()}'),
                  ),
              ],
            ),
            const SizedBox(height: AppSpacing.lg),
            if (enough)
              Text(
                'Tiền thừa: ${formatVnd(changeFor(total, received ?? total))}',
                key: const Key('cash_change'),
                style: theme.textTheme.headlineSmall?.copyWith(
                  color: sem?.success,
                ),
              )
            else
              Text(
                'Chưa đủ tiền',
                key: const Key('cash_short'),
                style: theme.textTheme.headlineSmall?.copyWith(
                  color: theme.colorScheme.error,
                ),
              ),
          ] else
            const Text(
              'Đã nhận tiền trong tài khoản?',
              key: Key('transfer_note'),
            ),
          if (_error != null) ...[
            const SizedBox(height: AppSpacing.lg),
            MaterialBanner(
              key: const Key('checkout_error'),
              content: Text(_error!),
              actions: [
                TextButton(
                  key: const Key('checkout_retry'),
                  onPressed: _busy ? null : _submit,
                  child: const Text('Thử lại'),
                ),
              ],
            ),
          ],
        ],
      ),
      bottomNavigationBar: SafeArea(
        child: Padding(
          padding: const EdgeInsets.all(AppSpacing.lg),
          child: FilledButton(
            key: const Key('checkout_submit'),
            style: FilledButton.styleFrom(minimumSize: const Size(0, 56)),
            onPressed: (!enough || _busy || cart.isEmpty) ? null : _submit,
            child: _busy
                ? const SizedBox(
                    width: 24,
                    height: 24,
                    child: CircularProgressIndicator(strokeWidth: 2),
                  )
                : const Text('Hoàn tất'),
          ),
        ),
      ),
    );
  }
}

/// A10: thanh toán thành công.
class CheckoutSuccessScreen extends StatelessWidget {
  const CheckoutSuccessScreen({super.key, required this.invoice});
  final Invoice invoice;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final sem = theme.extension<AppSemanticColors>();
    final cash = invoice.paymentMethod == 'Cash';
    return Scaffold(
      body: SafeArea(
        child: Padding(
          padding: const EdgeInsets.all(AppSpacing.xl),
          child: SizedBox(
            width: double.infinity,
            child: Column(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                Icon(Icons.check_circle, size: 96, color: sem?.success),
                const SizedBox(height: AppSpacing.md),
                Text(
                  'Thanh toán thành công',
                  style: theme.textTheme.titleLarge,
                ),
                const SizedBox(height: AppSpacing.md),
                Text(invoice.invoiceNo, key: const Key('success_invoice_no')),
                Text(
                  'Tổng: ${formatVnd(invoice.totalAmount)}',
                  key: const Key('success_total'),
                ),
                Text(cash ? 'Tiền mặt' : 'Chuyển khoản'),
                if (cash) ...[
                  const SizedBox(height: AppSpacing.lg),
                  Text(
                    'Tiền thừa: ${formatVnd(invoice.changeAmount)}',
                    key: const Key('success_change'),
                    style: theme.textTheme.headlineMedium?.copyWith(
                      color: sem?.success,
                    ),
                  ),
                ],
                const SizedBox(height: AppSpacing.xl),
                FilledButton(
                  key: const Key('success_new'),
                  style: FilledButton.styleFrom(minimumSize: const Size(0, 56)),
                  onPressed: () => context.go('/sell'),
                  child: const Text('Đơn mới'),
                ),
                TextButton(
                  key: const Key('success_view'),
                  onPressed: () => context.go('/invoices'),
                  child: const Text('Xem hóa đơn'),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
