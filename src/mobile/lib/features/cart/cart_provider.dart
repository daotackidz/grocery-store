import 'dart:convert';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../../core/auth.dart';
import '../../core/models.dart';

const maxQty = 9999;
const _prefsKey = 'cart_v1';

class CartLine {
  const CartLine({
    required this.productId,
    required this.code,
    required this.name,
    required this.unitName,
    required this.price,
    required this.qty,
    required this.stockQty,
    required this.trackStock,
    this.thumbUrl,
    this.scaleBarcode,
    this.lineId,
  });

  final int productId, qty;
  final String code, name, unitName;
  final num price, stockQty;
  final bool trackStock;
  final String? thumbUrl;

  /// Dòng hàng cân: mỗi tem một dòng riêng (BR-55), `lineId` phân biệt các dòng.
  final String? scaleBarcode, lineId;
  bool get isScale => scaleBarcode != null;

  num get amount => price * qty;
  bool get overStock => trackStock && qty > stockQty;

  CartLine withQty(int q) => CartLine(
    productId: productId,
    code: code,
    name: name,
    unitName: unitName,
    price: price,
    qty: q,
    stockQty: stockQty,
    trackStock: trackStock,
    thumbUrl: thumbUrl,
    scaleBarcode: scaleBarcode,
    lineId: lineId,
  );

  CartLine withThumb(String t) => CartLine(
    productId: productId,
    code: code,
    name: name,
    unitName: unitName,
    price: price,
    qty: qty,
    stockQty: stockQty,
    trackStock: trackStock,
    thumbUrl: t,
    scaleBarcode: scaleBarcode,
    lineId: lineId,
  );

  CartLine withPrice(num p) => CartLine(
    productId: productId,
    code: code,
    name: name,
    unitName: unitName,
    price: p,
    qty: qty,
    stockQty: stockQty,
    trackStock: trackStock,
    thumbUrl: thumbUrl,
    scaleBarcode: scaleBarcode,
    lineId: lineId,
  );

  Map<String, dynamic> toJson() => {
    'productId': productId,
    'code': code,
    'name': name,
    'unitName': unitName,
    'price': price,
    'qty': qty,
    'stockQty': stockQty,
    'trackStock': trackStock,
    'thumbUrl': thumbUrl,
    'scaleBarcode': scaleBarcode,
    'lineId': lineId,
  };

  factory CartLine.fromJson(Map<String, dynamic> j) => CartLine(
    productId: (j['productId'] as num).toInt(),
    code: j['code'] as String,
    name: j['name'] as String,
    unitName: j['unitName'] as String,
    price: j['price'] as num,
    qty: (j['qty'] as num).toInt(),
    stockQty: j['stockQty'] as num,
    trackStock: j['trackStock'] as bool,
    thumbUrl: j['thumbUrl'] as String?,
    scaleBarcode: j['scaleBarcode'] as String?,
    lineId: j['lineId'] as String?,
  );
}

int clampQty(int q) => q.clamp(1, maxQty);

/// Cộng dồn số lượng nếu đã có dòng cùng sản phẩm; số lượng bị chặn trong 1..9999.
List<CartLine> addToLines(List<CartLine> lines, Product p, int qty) {
  final i = lines.indexWhere((l) => !l.isScale && l.productId == p.id);
  if (i >= 0) {
    return [
      for (var k = 0; k < lines.length; k++)
        k == i ? lines[k].withQty(clampQty(lines[k].qty + qty)) : lines[k],
    ];
  }
  return [
    ...lines,
    CartLine(
      productId: p.id,
      code: p.code,
      name: p.name,
      unitName: p.unitName,
      price: p.salePrice,
      qty: clampQty(qty),
      stockQty: p.stockQty,
      trackStock: p.trackStock,
      thumbUrl: p.thumbUrl,
    ),
  ];
}

int _scaleSeq = 0;

/// Thêm một dòng hàng cân (1 tem = 1 dòng, không cộng dồn, thành tiền theo tem).
List<CartLine> addScaleLine(
  List<CartLine> lines,
  Product p,
  String scaleBarcode,
) => [
  ...lines,
  CartLine(
    productId: p.id,
    code: p.code,
    name: p.name,
    unitName: p.unitName,
    price: p.scaleAmount ?? p.salePrice,
    qty: 1,
    stockQty: 0,
    trackStock: false,
    thumbUrl: p.thumbUrl,
    scaleBarcode: scaleBarcode,
    lineId: '${DateTime.now().microsecondsSinceEpoch}_${_scaleSeq++}',
  ),
];

num cartTotal(List<CartLine> lines) =>
    lines.fold<num>(0, (s, l) => s + l.amount);

class CartState {
  const CartState({this.lines = const []});
  final List<CartLine> lines;
  num get total => cartTotal(lines);
  int get count => lines.length;
  bool get isEmpty => lines.isEmpty;
}

/// Giỏ lưu cục bộ, gắn với (người dùng, cửa hàng); khác một trong hai thì bỏ (BR-43).
class CartNotifier extends Notifier<CartState> {
  int? _userId, _storeId;

  @override
  CartState build() {
    final s = ref.watch(authProvider.select((a) => a.session));
    final user = s?.user.id, store = s?.store?.id;
    if (user != _userId || store != _storeId) {
      _userId = user;
      _storeId = store;
    }
    if (user != null && store != null) Future.microtask(_load);
    return const CartState();
  }

  Future<void> _load() async {
    final user = _userId, store = _storeId;
    final p = await SharedPreferences.getInstance();
    final raw = p.getString(_prefsKey);
    if (raw == null) return;
    try {
      final j = jsonDecode(raw) as Map<String, dynamic>;
      if (j['userId'] == user && j['storeId'] == store) {
        if (user == _userId && store == _storeId && state.isEmpty) {
          state = CartState(
            lines: [
              for (final l in j['lines'] as List)
                CartLine.fromJson(l as Map<String, dynamic>),
            ],
          );
        }
        return;
      }
    } catch (_) {}
    await p.remove(_prefsKey);
  }

  Future<void> _save() async {
    final p = await SharedPreferences.getInstance();
    if (state.isEmpty || _userId == null || _storeId == null) {
      await p.remove(_prefsKey);
      return;
    }
    await p.setString(
      _prefsKey,
      jsonEncode({
        'userId': _userId,
        'storeId': _storeId,
        'lines': [for (final l in state.lines) l.toJson()],
      }),
    );
  }

  void add(Product p, int qty) {
    state = CartState(lines: addToLines(state.lines, p, qty));
    _save();
  }

  void addScale(Product p, String scaleBarcode) {
    state = CartState(lines: addScaleLine(state.lines, p, scaleBarcode));
    _save();
  }

  void removeLine(CartLine line) {
    state = CartState(
      lines: state.lines
          .where(
            (l) => line.isScale
                ? l.lineId != line.lineId
                : l.isScale || l.productId != line.productId,
          )
          .toList(),
    );
    _save();
  }

  void setQty(int productId, int qty) {
    state = CartState(
      lines: [
        for (final l in state.lines)
          !l.isScale && l.productId == productId ? l.withQty(clampQty(qty)) : l,
      ],
    );
    _save();
  }

  void remove(int productId) {
    state = CartState(
      lines: state.lines
          .where((l) => l.isScale || l.productId != productId)
          .toList(),
    );
    _save();
  }

  /// Cập nhật đơn giá theo giá mới server báo (productId -> giá).
  void applyPrices(Map<int, num> prices) {
    state = CartState(
      lines: [
        for (final l in state.lines)
          !l.isScale && prices.containsKey(l.productId)
              ? l.withPrice(prices[l.productId]!)
              : l,
      ],
    );
    _save();
  }

  void setThumb(int productId, String thumbUrl) {
    state = CartState(
      lines: [
        for (final l in state.lines)
          l.productId == productId ? l.withThumb(thumbUrl) : l,
      ],
    );
    _save();
  }

  void removeMany(Set<int> ids) {
    state = CartState(
      lines: state.lines.where((l) => !ids.contains(l.productId)).toList(),
    );
    _save();
  }

  Future<void> clear() async {
    state = const CartState();
    await _save();
  }
}

final cartProvider = NotifierProvider<CartNotifier, CartState>(
  CartNotifier.new,
);
