import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/models.dart';
import 'package:grocery_mobile/core/theme.dart';
import 'package:grocery_mobile/features/products/product_api.dart';
import 'package:grocery_mobile/features/products/product_form_screen.dart';

void main() {
  testWidgets('A12: các ô bắt buộc có placeholder đúng bảng 3.2', (t) async {
    await t.pumpWidget(
      ProviderScope(
        overrides: [
          categoriesProvider.overrideWith((ref) async => <IdName>[]),
          unitsProvider.overrideWith((ref) async => <IdName>[]),
        ],
        child: MaterialApp(
          theme: buildAppTheme(),
          home: const ProductFormScreen(),
        ),
      ),
    );
    await t.pumpAndSettle();
    final hints = t
        .widgetList<InputDecorator>(find.byType(InputDecorator))
        .map((d) => d.decoration.hintText)
        .toList();
    expect(
      hints,
      containsAll([
        'VD: Mì Hảo Hảo tôm chua cay 75g',
        'Chọn danh mục',
        'Chọn đơn vị tính',
        'VD: 5.000',
      ]),
    );
  });
}
