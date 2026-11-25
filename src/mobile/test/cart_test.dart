import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/models.dart';
import 'package:grocery_mobile/features/cart/cart_provider.dart';

Product prod(int id, num price, {num stock = 10, bool track = true}) => Product(
  id: id,
  code: 'SP$id',
  barcode: null,
  name: 'SP $id',
  categoryId: 1,
  categoryName: 'c',
  unitId: 1,
  unitName: 'cai',
  salePrice: price,
  costPrice: null,
  stockQty: stock,
  trackStock: track,
  version: 1,
);

void main() {
  test('tong tien = tong don gia x so luong', () {
    var l = addToLines([], prod(1, 5000), 2);
    l = addToLines(l, prod(2, 12500), 3);
    expect(cartTotal(l), 5000 * 2 + 12500 * 3);
  });

  test('them cung san pham thi cong don so luong', () {
    var l = addToLines([], prod(1, 5000), 2);
    l = addToLines(l, prod(1, 5000), 3);
    expect(l.length, 1);
    expect(l.first.qty, 5);
  });

  test('so luong bi gioi han 1..9999', () {
    expect(clampQty(0), 1);
    expect(clampQty(-5), 1);
    expect(clampQty(20000), 9999);
    final l = addToLines(addToLines([], prod(1, 1), 9000), prod(1, 1), 5000);
    expect(l.first.qty, 9999);
    expect(addToLines([], prod(1, 1), 0).first.qty, 1);
  });

  test('canh bao ton khi vuot ton va co theo doi ton', () {
    expect(addToLines([], prod(1, 1, stock: 1), 2).first.overStock, true);
    expect(addToLines([], prod(1, 1, stock: 1), 1).first.overStock, false);
    expect(
      addToLines([], prod(1, 1, stock: 1, track: false), 5).first.overStock,
      false,
    );
  });
}
