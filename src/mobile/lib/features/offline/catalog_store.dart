import 'dart:convert';
import 'dart:io';

import 'package:path_provider/path_provider.dart';

/// Bỏ dấu tiếng Việt, hạ chữ thường để tìm theo tên không dấu.
const _foldGroups = {
  'a': 'àáạảãâầấậẩẫăằắặẳẵ',
  'e': 'èéẹẻẽêềếệểễ',
  'i': 'ìíịỉĩ',
  'o': 'òóọỏõôồốộổỗơờớợởỡ',
  'u': 'ùúụủũưừứựửữ',
  'y': 'ỳýỵỷỹ',
  'd': 'đ',
};
final _foldMap = {
  for (final e in _foldGroups.entries)
    for (final c in e.value.split('')) c: e.key,
};

String foldVietnamese(String s) {
  final b = StringBuffer();
  for (final r in s.toLowerCase().runes) {
    final c = String.fromCharCode(r);
    b.write(_foldMap[c] ?? c);
  }
  return b.toString();
}

class CatalogItem {
  const CatalogItem({
    required this.id,
    required this.code,
    required this.name,
    required this.unitId,
    required this.unitName,
    required this.salePrice,
    this.barcode,
    this.scaleCode,
    this.approvalStatus,
    this.thumbUrl,
    this.imageUnavailable = false,
    this.expiryDate,
  });

  final int id, unitId;
  final String code, name, unitName;
  final String? barcode, scaleCode, approvalStatus, thumbUrl, expiryDate;
  final bool imageUnavailable;
  final num salePrice;

  factory CatalogItem.fromJson(Map<String, dynamic> j) => CatalogItem(
    id: (j['id'] as num).toInt(),
    code: j['code'] as String,
    barcode: j['barcode'] as String?,
    scaleCode: j['scaleCode'] as String?,
    name: j['name'] as String,
    unitId: (j['unitId'] as num?)?.toInt() ?? 0,
    unitName: (j['unitName'] as String?) ?? '',
    salePrice: j['salePrice'] as num,
    approvalStatus: j['approvalStatus'] as String?,
    thumbUrl: j['thumbUrl'] as String?,
    imageUnavailable: (j['imageUnavailable'] as bool?) ?? false,
    expiryDate: j['expiryDate'] as String?,
  );

  Map<String, dynamic> toJson() => {
    'id': id,
    'code': code,
    'barcode': barcode,
    'scaleCode': scaleCode,
    'name': name,
    'unitId': unitId,
    'unitName': unitName,
    'salePrice': salePrice,
    'approvalStatus': approvalStatus,
    'thumbUrl': thumbUrl,
    'imageUnavailable': imageUnavailable,
    'expiryDate': expiryDate,
  };
}

class ScaleConfig {
  const ScaleConfig({
    this.enabled = false,
    this.prefix = '20',
    this.priceUnit = 1,
  });

  final bool enabled;
  final String prefix;
  final int priceUnit;

  factory ScaleConfig.fromJson(Map<String, dynamic>? j) => j == null
      ? const ScaleConfig()
      : ScaleConfig(
          enabled: (j['scaleEnabled'] as bool?) ?? false,
          prefix: (j['scalePrefix'] ?? '20').toString(),
          priceUnit: (j['scalePriceUnit'] as num?)?.toInt() ?? 1,
        );

  Map<String, dynamic> toJson() => {
    'scaleEnabled': enabled,
    'scalePrefix': prefix,
    'scalePriceUnit': priceUnit,
  };
}

/// Ảnh chụp danh mục của một cửa hàng tại một lần đồng bộ.
class CatalogData {
  CatalogData({
    required this.storeId,
    required this.items,
    required this.scale,
    required this.nextSince,
    required this.syncedAt,
  });

  final int storeId;
  final Map<int, CatalogItem> items;
  final ScaleConfig scale;
  final String nextSince;
  final DateTime syncedAt;

  factory CatalogData.fromJson(Map<String, dynamic> j) => CatalogData(
    storeId: (j['storeId'] as num).toInt(),
    items: {
      for (final e in (j['items'] as List))
        (e['id'] as num).toInt(): CatalogItem.fromJson(
          e as Map<String, dynamic>,
        ),
    },
    scale: ScaleConfig.fromJson(j['scale'] as Map<String, dynamic>?),
    nextSince: j['nextSince'] as String,
    syncedAt: DateTime.parse(j['syncedAt'] as String),
  );

  Map<String, dynamic> toJson() => {
    'storeId': storeId,
    'items': [for (final i in items.values) i.toJson()],
    'scale': scale.toJson(),
    'nextSince': nextSince,
    'syncedAt': syncedAt.toUtc().toIso8601String(),
  };
}

abstract class CatalogStorage {
  Future<String?> read();
  Future<void> write(String content);
  Future<void> delete();
}

class MemoryCatalogStorage implements CatalogStorage {
  String? content;
  @override
  Future<String?> read() async => content;
  @override
  Future<void> write(String content) async => this.content = content;
  @override
  Future<void> delete() async => content = null;
}

/// Ghi ra tệp tạm rồi đổi tên nên không bao giờ để lại tệp hỏng dở.
class FileCatalogStorage implements CatalogStorage {
  Future<File?> _file() async {
    try {
      final d = await getApplicationSupportDirectory();
      return File('${d.path}/catalog.json');
    } catch (_) {
      return null;
    }
  }

  @override
  Future<String?> read() async {
    final f = await _file();
    if (f == null || !await f.exists()) return null;
    return f.readAsString();
  }

  @override
  Future<void> write(String content) async {
    final f = await _file();
    if (f == null) return;
    final tmp = File('${f.path}.tmp');
    await tmp.writeAsString(content, flush: true);
    await tmp.rename(f.path);
  }

  @override
  Future<void> delete() async {
    final f = await _file();
    if (f != null && await f.exists()) await f.delete();
  }
}

/// Kho cục bộ: dữ liệu giữ trong bộ nhớ kèm chỉ mục, ghi tệp để sống qua lần mở app.
class CatalogStore {
  CatalogStore(this.storage);

  final CatalogStorage storage;
  CatalogData? _data;
  var _byBarcode = <String, CatalogItem>{};
  var _byCode = <String, CatalogItem>{};
  var _byScale = <String, CatalogItem>{};
  var _names = <(String, CatalogItem)>[];

  CatalogData? get data => _data;
  int get count => _data?.items.length ?? 0;

  Future<void> load() async {
    try {
      final raw = await storage.read();
      if (raw == null) return;
      _index(CatalogData.fromJson(jsonDecode(raw) as Map<String, dynamic>));
    } catch (_) {
      // Tệp hỏng thì coi như chưa có dữ liệu, lần đồng bộ sau tải lại toàn bộ.
      _data = null;
    }
  }

  /// Ghi tệp trước, đổi bộ nhớ sau: lỗi ghi thì dữ liệu cũ vẫn nguyên.
  Future<void> replace(CatalogData d) async {
    await storage.write(jsonEncode(d.toJson()));
    _index(d);
  }

  Future<void> clear() async {
    _data = null;
    _byBarcode = {};
    _byCode = {};
    _byScale = {};
    _names = [];
    await storage.delete();
  }

  void _index(CatalogData d) {
    final bc = <String, CatalogItem>{}, cd = <String, CatalogItem>{};
    final sc = <String, CatalogItem>{};
    final names = <(String, CatalogItem)>[];
    for (final i in d.items.values) {
      if (i.barcode != null && i.barcode!.isNotEmpty) {
        bc[i.barcode!.toUpperCase()] = i;
      }
      cd[i.code.toUpperCase()] = i;
      if (i.scaleCode != null && i.scaleCode!.isNotEmpty) sc[i.scaleCode!] = i;
      names.add((foldVietnamese(i.name), i));
    }
    _byBarcode = bc;
    _byCode = cd;
    _byScale = sc;
    _names = names;
    _data = d;
  }

  CatalogItem? byBarcode(String s) => _byBarcode[s.toUpperCase()];
  CatalogItem? byCode(String s) => _byCode[s.toUpperCase()];
  CatalogItem? byScaleCode(String s) => _byScale[s];

  /// Tìm theo tên không dấu, mọi từ khóa đều phải có mặt.
  List<CatalogItem> searchName(String q, {int limit = 20}) {
    final words = foldVietnamese(
      q,
    ).split(RegExp(r'\s+')).where((w) => w.isNotEmpty).toList();
    if (words.isEmpty) return const [];
    final out = <CatalogItem>[];
    for (final (n, i) in _names) {
      if (words.every(n.contains)) {
        out.add(i);
        if (out.length >= limit) break;
      }
    }
    return out;
  }
}
