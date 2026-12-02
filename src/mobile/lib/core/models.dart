import 'package:flutter/painting.dart';

Color parseHexColor(String? hex) {
  final h = (hex ?? '').replaceFirst('#', '');
  final v = int.tryParse(h, radix: 16);
  return (h.length == 6 && v != null)
      ? Color(0xFF000000 | v)
      : const Color(0xFFD97757);
}

/// `yyyy-MM-dd` -> `dd/MM/yyyy` bằng tách chuỗi để không lệch ngày theo múi giờ.
String? formatExpiry(String? iso) {
  final m = RegExp(r'^(\d{4})-(\d{2})-(\d{2})').firstMatch(iso ?? '');
  return m == null ? null : '${m[3]}/${m[2]}/${m[1]}';
}

class StoreInfo {
  StoreInfo({
    required this.id,
    required this.storeCode,
    required this.name,
    required this.color,
    required this.isActive,
  });

  final int id;
  final String storeCode, name, color;
  final bool isActive;

  factory StoreInfo.fromJson(Map<String, dynamic> j) => StoreInfo(
    id: (j['id'] as num).toInt(),
    storeCode: j['storeCode'] as String,
    name: j['name'] as String,
    color: (j['color'] as String?) ?? '#D97757',
    isActive: (j['isActive'] as bool?) ?? true,
  );

  Map<String, dynamic> toJson() => {
    'id': id,
    'storeCode': storeCode,
    'name': name,
    'color': color,
    'isActive': isActive,
  };
}

class UserInfo {
  UserInfo({
    required this.id,
    required this.username,
    required this.fullName,
    required this.role,
    required this.canManageProducts,
    required this.mustChangePassword,
  });

  final int id;
  final String username, fullName, role;
  final bool canManageProducts, mustChangePassword;

  bool get isAdmin => role == 'Admin' || role == 'SuperAdmin';

  factory UserInfo.fromJson(Map<String, dynamic> j) => UserInfo(
    id: (j['id'] as num).toInt(),
    username: j['username'] as String,
    fullName: (j['fullName'] as String?) ?? '',
    role: j['role'] as String,
    canManageProducts: (j['canManageProducts'] as bool?) ?? false,
    mustChangePassword: (j['mustChangePassword'] as bool?) ?? false,
  );

  Map<String, dynamic> toJson() => {
    'id': id,
    'username': username,
    'fullName': fullName,
    'role': role,
    'canManageProducts': canManageProducts,
    'mustChangePassword': mustChangePassword,
  };
}

class AuthSession {
  AuthSession({
    required this.accessToken,
    required this.refreshToken,
    required this.user,
    required this.store,
    required this.requiresStoreSelection,
  });

  final String accessToken, refreshToken;
  final UserInfo user;
  final StoreInfo? store;
  final bool requiresStoreSelection;

  factory AuthSession.fromJson(Map<String, dynamic> j) => AuthSession(
    accessToken: j['accessToken'] as String,
    refreshToken: j['refreshToken'] as String,
    user: UserInfo.fromJson(j['user'] as Map<String, dynamic>),
    store: j['store'] == null
        ? null
        : StoreInfo.fromJson(j['store'] as Map<String, dynamic>),
    requiresStoreSelection: (j['requiresStoreSelection'] as bool?) ?? false,
  );
}

class MeResponse {
  MeResponse({required this.lastStoreId, required this.stores, this.user});

  final UserInfo? user;
  final int? lastStoreId;
  final List<StoreInfo> stores;

  factory MeResponse.fromJson(Map<String, dynamic> j) => MeResponse(
    user: j['user'] == null
        ? null
        : UserInfo.fromJson(j['user'] as Map<String, dynamic>),
    lastStoreId: (j['lastStoreId'] as num?)?.toInt(),
    stores: (j['stores'] as List)
        .map((e) => StoreInfo.fromJson(e as Map<String, dynamic>))
        .toList(),
  );
}

class IdName {
  IdName({required this.id, required this.name});
  final int id;
  final String name;

  factory IdName.fromJson(Map<String, dynamic> j) =>
      IdName(id: (j['id'] as num).toInt(), name: j['name'] as String);
}

class Product {
  Product({
    required this.id,
    required this.code,
    required this.barcode,
    required this.name,
    required this.categoryId,
    required this.categoryName,
    required this.unitId,
    required this.unitName,
    required this.salePrice,
    required this.costPrice,
    required this.stockQty,
    required this.trackStock,
    required this.version,
    this.approvalStatus,
    this.rejectReason,
    this.thumbUrl,
    this.imageUrl,
    this.imageUnavailable = false,
    this.scaleCode,
    this.scaleAmount,
    this.expiryDate,
  });

  final int id, categoryId, unitId, version;
  final String code, name, categoryName, unitName;
  final String? barcode, approvalStatus, rejectReason, thumbUrl, imageUrl;
  final bool imageUnavailable;
  final String? scaleCode;

  /// Ngày thuần `yyyy-MM-dd`, null = không có hạn.
  final String? expiryDate;

  /// Chỉ có khi kết quả là giải mã tem cân: thành tiền theo tem.
  final num? scaleAmount;
  final num salePrice, stockQty;
  final num? costPrice;
  final bool trackStock;

  factory Product.fromJson(Map<String, dynamic> j) => Product(
    id: (j['id'] as num).toInt(),
    code: j['code'] as String,
    barcode: j['barcode'] as String?,
    name: j['name'] as String,
    categoryId: (j['categoryId'] as num).toInt(),
    categoryName: (j['categoryName'] as String?) ?? '',
    unitId: (j['unitId'] as num).toInt(),
    unitName: (j['unitName'] as String?) ?? '',
    salePrice: j['salePrice'] as num,
    costPrice: j['costPrice'] as num?,
    stockQty: (j['stockQty'] as num?) ?? 0,
    trackStock: (j['trackStock'] as bool?) ?? true,
    version: (j['version'] as num).toInt(),
    approvalStatus: j['approvalStatus'] as String?,
    rejectReason: j['rejectReason'] as String?,
    thumbUrl: j['thumbUrl'] as String?,
    imageUrl: j['imageUrl'] as String?,
    imageUnavailable: (j['imageUnavailable'] as bool?) ?? false,
    scaleCode: j['scaleCode'] as String?,
    scaleAmount: j['scaleAmount'] as num?,
    expiryDate: j['expiryDate'] as String?,
  );
}
