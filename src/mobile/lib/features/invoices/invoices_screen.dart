import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:intl/intl.dart';

import '../../core/api_client.dart';
import '../../core/auth.dart';
import '../../core/theme.dart';
import '../products/product_api.dart';

/// Giờ Việt Nam (UTC+7) từ chuỗi thời gian UTC của API.
String formatVnTime(String iso, {bool withDate = false}) {
  final t = DateTime.parse(iso).toUtc().add(const Duration(hours: 7));
  return DateFormat(withDate ? 'HH:mm dd/MM/yyyy' : 'HH:mm').format(t);
}

class InvoiceSummary {
  InvoiceSummary({
    required this.id,
    required this.invoiceNo,
    required this.sellerName,
    required this.totalAmount,
    required this.status,
    required this.createdAt,
  });

  final int id;
  final String invoiceNo, sellerName, status, createdAt;
  final num totalAmount;
  bool get cancelled => status == 'Cancelled';

  factory InvoiceSummary.fromJson(Map<String, dynamic> j) => InvoiceSummary(
    id: (j['id'] as num).toInt(),
    invoiceNo: j['invoiceNo'] as String,
    sellerName: (j['sellerName'] as String?) ?? '',
    totalAmount: j['totalAmount'] as num,
    status: j['status'] as String,
    createdAt: j['createdAt'] as String,
  );
}

class InvoicePage {
  InvoicePage(this.items, this.page, this.totalPages);
  final List<InvoiceSummary> items;
  final int page, totalPages;
}

class InvoiceLine {
  InvoiceLine(
    this.name,
    this.unitName,
    this.unitPrice,
    this.quantity,
    this.total, [
    this.isScale = false,
  ]);
  final String name, unitName;
  final num unitPrice, quantity, total;
  final bool isScale;
}

class InvoiceDetail {
  InvoiceDetail({
    required this.summary,
    required this.paymentMethod,
    required this.cashReceived,
    required this.changeAmount,
    required this.items,
    this.cancelReason,
    this.cancelledAt,
  });

  final InvoiceSummary summary;
  final String paymentMethod;
  final num cashReceived, changeAmount;
  final List<InvoiceLine> items;
  final String? cancelReason, cancelledAt;

  factory InvoiceDetail.fromJson(Map<String, dynamic> j) => InvoiceDetail(
    summary: InvoiceSummary.fromJson(j),
    paymentMethod: j['paymentMethod'] as String,
    cashReceived: (j['cashReceived'] as num?) ?? 0,
    changeAmount: (j['changeAmount'] as num?) ?? 0,
    cancelReason: j['cancelReason'] as String?,
    cancelledAt: j['cancelledAt'] as String?,
    items: [
      for (final i in (j['items'] as List? ?? []))
        InvoiceLine(
          (i as Map)['productName'] as String,
          (i['unitName'] as String?) ?? '',
          i['unitPrice'] as num,
          i['quantity'] as num,
          i['lineTotal'] as num,
          (i['isScaleItem'] as bool?) ?? false,
        ),
    ],
  );
}

class InvoiceListApi {
  InvoiceListApi(this._dio);
  final Dio _dio;

  Future<InvoicePage> list({int page = 1}) async {
    try {
      final res = await _dio.get<Map<String, dynamic>>(
        '/api/invoices',
        queryParameters: {'page': page, 'pageSize': 20},
      );
      final d = res.data!;
      return InvoicePage(
        [
          for (final i in d['items'] as List)
            InvoiceSummary.fromJson(i as Map<String, dynamic>),
        ],
        (d['page'] as num).toInt(),
        (d['totalPages'] as num).toInt(),
      );
    } catch (e) {
      throw ApiException.from(e);
    }
  }

  Future<InvoiceDetail> get(int id) async {
    try {
      final res = await _dio.get<Map<String, dynamic>>('/api/invoices/$id');
      return InvoiceDetail.fromJson(res.data!);
    } catch (e) {
      throw ApiException.from(e);
    }
  }
}

final invoiceListApiProvider = Provider<InvoiceListApi>(
  (ref) => InvoiceListApi(ref.watch(apiProvider)),
);

/// A13: hóa đơn của tôi (Staff: trong ngày; Admin: do API quyết định).
class InvoicesScreen extends ConsumerStatefulWidget {
  const InvoicesScreen({super.key});

  @override
  ConsumerState<InvoicesScreen> createState() => _InvoicesScreenState();
}

class _InvoicesScreenState extends ConsumerState<InvoicesScreen> {
  final _items = <InvoiceSummary>[];
  int _page = 0, _totalPages = 1;
  bool _loading = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    _load(reset: true);
  }

  Future<void> _load({bool reset = false}) async {
    if (_loading) return;
    setState(() {
      _loading = true;
      _error = null;
      if (reset) {
        _items.clear();
        _page = 0;
        _totalPages = 1;
      }
    });
    try {
      final p = await ref.read(invoiceListApiProvider).list(page: _page + 1);
      if (!mounted) return;
      setState(() {
        _items.addAll(p.items);
        _page = p.page;
        _totalPages = p.totalPages;
      });
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = friendlyError(e));
    }
    if (mounted) setState(() => _loading = false);
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final sem = theme.extension<AppSemanticColors>();
    Widget body;
    if (_items.isEmpty && _loading) {
      body = const Center(child: CircularProgressIndicator());
    } else if (_items.isEmpty && _error != null) {
      body = Center(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(_error!, key: const Key('invoices_error')),
            TextButton(
              key: const Key('invoices_retry'),
              onPressed: () => _load(reset: true),
              child: const Text('Thử lại'),
            ),
          ],
        ),
      );
    } else if (_items.isEmpty) {
      body = const Center(
        child: Text('Hôm nay chưa có hóa đơn', key: Key('invoices_empty')),
      );
    } else {
      body = ListView(
        key: const Key('invoices_list'),
        children: [
          for (final i in _items)
            ListTile(
              key: Key('invoice_${i.id}'),
              title: Text(i.invoiceNo),
              subtitle: Text(formatVnTime(i.createdAt)),
              trailing: Column(
                mainAxisAlignment: MainAxisAlignment.center,
                crossAxisAlignment: CrossAxisAlignment.end,
                children: [
                  Text(
                    formatVnd(i.totalAmount),
                    style: theme.textTheme.titleMedium,
                  ),
                  Text(
                    i.cancelled ? 'Đã hủy' : 'Hoàn tất',
                    style: TextStyle(
                      color: i.cancelled
                          ? theme.colorScheme.error
                          : sem?.success,
                    ),
                  ),
                ],
              ),
              onTap: () => context.push('/invoices/${i.id}'),
            ),
          if (_error != null)
            Padding(
              padding: const EdgeInsets.all(AppSpacing.md),
              child: Text(_error!, key: const Key('invoices_error')),
            ),
          if (_page < _totalPages)
            TextButton(
              key: const Key('invoices_more'),
              onPressed: _loading ? null : () => _load(),
              child: const Text('Tải thêm'),
            ),
        ],
      );
    }
    return RefreshIndicator(
      onRefresh: () => _load(reset: true),
      child: _items.isEmpty
          ? LayoutBuilder(
              builder: (_, c) => SingleChildScrollView(
                physics: const AlwaysScrollableScrollPhysics(),
                child: SizedBox(height: c.maxHeight, child: body),
              ),
            )
          : body,
    );
  }
}

/// A13b: chi tiết hóa đơn, chỉ xem.
class InvoiceDetailScreen extends ConsumerWidget {
  const InvoiceDetailScreen({super.key, required this.id});
  final int id;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    return Scaffold(
      appBar: AppBar(title: const Text('Chi tiết hóa đơn')),
      body: FutureBuilder<InvoiceDetail>(
        future: ref.read(invoiceListApiProvider).get(id),
        builder: (context, snap) {
          if (snap.hasError) {
            final e = snap.error;
            return Center(
              child: Text(
                e is ApiException ? friendlyError(e) : 'Đã xảy ra lỗi',
                key: const Key('invoice_detail_error'),
              ),
            );
          }
          final d = snap.data;
          if (d == null) {
            return const Center(child: CircularProgressIndicator());
          }
          final theme = Theme.of(context);
          final s = d.summary;
          final cash = d.paymentMethod == 'Cash';
          return ListView(
            key: const Key('invoice_detail'),
            padding: const EdgeInsets.all(AppSpacing.lg),
            children: [
              Text(
                s.invoiceNo,
                key: const Key('detail_invoice_no'),
                style: theme.textTheme.titleLarge,
              ),
              Text(formatVnTime(s.createdAt, withDate: true)),
              if (s.sellerName.isNotEmpty) Text('Người bán: ${s.sellerName}'),
              if (s.cancelled) ...[
                const SizedBox(height: AppSpacing.sm),
                Text(
                  'Đã hủy${d.cancelReason == null ? '' : ': ${d.cancelReason}'}',
                  key: const Key('detail_cancelled'),
                  style: TextStyle(color: theme.colorScheme.error),
                ),
              ],
              const Divider(height: AppSpacing.xl),
              for (final l in d.items)
                ListTile(
                  contentPadding: EdgeInsets.zero,
                  title: Text(l.name),
                  subtitle: Text(
                    l.isScale
                        ? 'Hàng cân'
                        : '${l.quantity} ${l.unitName} x ${formatVnd(l.unitPrice)}',
                    key: l.isScale ? const Key('scale_label') : null,
                  ),
                  trailing: Text(formatVnd(l.total)),
                ),
              const Divider(height: AppSpacing.xl),
              Text(
                'Tổng: ${formatVnd(s.totalAmount)}',
                key: const Key('detail_total'),
                style: theme.textTheme.titleLarge,
              ),
              Text(cash ? 'Tiền mặt' : 'Chuyển khoản'),
              if (cash) ...[
                Text('Khách đưa: ${formatVnd(d.cashReceived)}'),
                Text('Tiền thừa: ${formatVnd(d.changeAmount)}'),
              ],
            ],
          );
        },
      ),
    );
  }
}
