import 'package:intl/intl.dart';

import '../../core/api_client.dart';
import '../../core/models.dart';
import '../scan/scan_logic.dart';
import 'catalog_store.dart';

enum OfflineAge { fresh, stale, blocked }

/// > 24 giờ cảnh báo, > 7 ngày chặn (BR-67).
OfflineAge offlineAge(DateTime syncedAt, DateTime now) {
  final d = now.difference(syncedAt);
  if (d > const Duration(days: 7)) return OfflineAge.blocked;
  if (d > const Duration(hours: 24)) return OfflineAge.stale;
  return OfflineAge.fresh;
}

String formatClock(DateTime t) => DateFormat('HH:mm').format(t.toLocal());
String formatClockDate(DateTime t) =>
    DateFormat('HH:mm dd/MM').format(t.toLocal());

/// BR-68: mất mạng, hết 3 giây, lỗi kết nối hoặc 5xx là offline; 4xx thì không.
bool isOfflineFailure(ApiException e) =>
    e.code == 'NETWORK' || (e.status ?? 0) >= 500;

const offlineBlockedMessage = 'Dữ liệu offline đã quá 7 ngày, hãy kết nối mạng';

Product _toProduct(CatalogItem i, {num? scaleAmount}) => Product(
  id: i.id,
  code: i.code,
  barcode: i.barcode,
  name: i.name,
  categoryId: 0,
  categoryName: '',
  unitId: i.unitId,
  unitName: i.unitName,
  salePrice: i.salePrice,
  costPrice: null,
  stockQty: 0,
  trackStock: false,
  version: 0,
  approvalStatus: i.approvalStatus,
  thumbUrl: i.thumbUrl,
  imageUnavailable: i.imageUnavailable,
  scaleCode: i.scaleCode,
  scaleAmount: scaleAmount,
  expiryDate: i.expiryDate,
);

Product offlineProduct(CatalogItem i) => _toProduct(i);

LookupResult _found(Product p) =>
    LookupResult(LookupKind.found, product: p, offline: true);

bool _validEan13(String s) {
  var sum = 0;
  for (var i = 0; i < 12; i++) {
    final d = s.codeUnitAt(i) - 48;
    sum += i.isEven ? d : d * 3;
  }
  return (10 - sum % 10) % 10 == s.codeUnitAt(12) - 48;
}

LookupResult _scale(CatalogStore store, ScaleConfig cfg, String q) {
  if (!_validEan13(q)) {
    return const LookupResult(
      LookupKind.scaleError,
      message: 'Mã cân không hợp lệ',
      offline: true,
    );
  }
  final amount = int.parse(q.substring(7, 12)) * cfg.priceUnit;
  if (amount == 0) {
    return const LookupResult(
      LookupKind.scaleError,
      message: 'Tem cân có giá 0',
      offline: true,
    );
  }
  final code = q.substring(2, 7);
  final item = store.byScaleCode(code);
  if (item == null) {
    return LookupResult(
      LookupKind.scaleError,
      message: 'Không tìm thấy hàng cân mã $code',
      offline: true,
    );
  }
  return _found(_toProduct(item, scaleAmount: amount));
}

LookupResult offlineNotFound(DateTime syncedAt) => LookupResult(
  LookupKind.notFound,
  message:
      'Không tìm thấy trong dữ liệu offline '
      '(cập nhật lúc ${formatClockDate(syncedAt)})',
  offline: true,
);

/// Cùng thứ tự với API: barcode (12 <-> 13 số) -> tem cân -> `store:code` -> code.
LookupResult offlineLookup(
  CatalogStore store,
  String raw, {
  required String storeCode,
}) {
  final data = store.data;
  if (data == null) {
    return const LookupResult(
      LookupKind.error,
      message: 'Chưa có dữ liệu offline',
      offline: true,
    );
  }
  final q = raw.trim();
  final variants = <String>{
    q,
    if (RegExp(r'^\d{12}$').hasMatch(q)) '0$q',
    if (RegExp(r'^0\d{12}$').hasMatch(q)) q.substring(1),
  };
  for (final v in variants) {
    final hit = store.byBarcode(v);
    if (hit != null) return _found(_toProduct(hit));
  }
  final cfg = data.scale;
  if (cfg.enabled &&
      RegExp(r'^\d{13}$').hasMatch(q) &&
      q.startsWith(cfg.prefix)) {
    return _scale(store, cfg, q);
  }
  var code = q;
  final colon = q.indexOf(':');
  if (colon >= 0) {
    final sc = q.substring(0, colon);
    if (sc.toUpperCase() != storeCode.toUpperCase()) {
      return LookupResult(
        LookupKind.otherStore,
        message: 'Tem này thuộc cửa hàng khác ($sc)',
        offline: true,
      );
    }
    code = q.substring(colon + 1);
  }
  final hit = store.byCode(code);
  return hit == null ? offlineNotFound(data.syncedAt) : _found(_toProduct(hit));
}
