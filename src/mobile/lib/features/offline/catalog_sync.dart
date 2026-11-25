import 'package:dio/dio.dart';

import '../../core/api_client.dart';
import 'catalog_store.dart';

class SyncPage {
  SyncPage({
    required this.upserts,
    required this.removedIds,
    required this.nextCursor,
    required this.nextSince,
    required this.scale,
  });

  final List<CatalogItem> upserts;
  final List<int> removedIds;
  final String? nextCursor;
  final String nextSince;
  final ScaleConfig scale;

  factory SyncPage.fromJson(Map<String, dynamic> j) => SyncPage(
    upserts: [
      for (final e in (j['upserts'] as List))
        CatalogItem.fromJson(e as Map<String, dynamic>),
    ],
    removedIds: [for (final e in (j['removedIds'] as List)) (e as num).toInt()],
    nextCursor: j['nextCursor'] as String?,
    nextSince: j['nextSince'] as String,
    scale: ScaleConfig.fromJson(j['scale'] as Map<String, dynamic>?),
  );
}

typedef SyncFetcher =
    Future<SyncPage> Function({String? since, String? cursor, int limit});

const syncPageSize = 1000;
const maxOfflineAge = Duration(days: 7);

/// GET /api/catalog/sync (docs/04 mục 10.13).
SyncFetcher dioSyncFetcher(Dio dio) =>
    ({String? since, String? cursor, int limit = syncPageSize}) async {
      try {
        final res = await dio.get<Map<String, dynamic>>(
          '/api/catalog/sync',
          queryParameters: {'since': ?since, 'cursor': ?cursor, 'limit': limit},
        );
        return SyncPage.fromJson(res.data!);
      } catch (e) {
        throw ApiException.from(e);
      }
    };

/// Tải toàn bộ hoặc gia tăng rồi trả ảnh chụp mới. Không đụng kho: lỗi ở bất kỳ
/// trang nào thì ném ra và dữ liệu cũ vẫn nguyên (BR-66).
Future<CatalogData> fetchCatalog({
  required SyncFetcher fetch,
  required int storeId,
  required DateTime now,
  CatalogData? current,
}) async {
  // Quá 7 ngày hoặc khác cửa hàng thì tải lại toàn bộ (BR-67).
  final usable =
      current != null &&
      current.storeId == storeId &&
      now.difference(current.syncedAt) <= maxOfflineAge;
  final since = usable ? current.nextSince : null;
  final items = usable ? Map.of(current.items) : <int, CatalogItem>{};
  String? cursor, firstSince;
  var scale = usable ? current.scale : const ScaleConfig();
  do {
    final page = await fetch(since: since, cursor: cursor, limit: syncPageSize);
    firstSince ??= page.nextSince;
    for (final id in page.removedIds) {
      items.remove(id);
    }
    for (final i in page.upserts) {
      items[i.id] = i;
    }
    scale = page.scale;
    cursor = page.nextCursor;
  } while (cursor != null);
  return CatalogData(
    storeId: storeId,
    items: items,
    scale: scale,
    nextSince: firstSince,
    syncedAt: now,
  );
}
