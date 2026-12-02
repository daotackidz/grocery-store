import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../features/account/account_screen.dart';
import '../features/auth/change_password_screen.dart';
import '../features/auth/login_screen.dart';
import '../features/auth/store_select_screen.dart';
import '../features/cart/cart_screen.dart';
import '../features/checkout/checkout_api.dart';
import '../features/checkout/checkout_screen.dart';
import '../features/invoices/invoices_screen.dart';
import '../features/offline/offline_state.dart';
import '../features/products/my_products_screen.dart';
import '../features/products/product_form_screen.dart';
import '../features/products/products_screen.dart';
import '../features/scan/scan_screen.dart';
import '../features/shell/shell_scaffold.dart';
import 'auth.dart';
import 'models.dart';

final routerProvider = Provider<GoRouter>((ref) {
  final refresh = ValueNotifier<int>(0);
  ref.listen(authProvider, (_, _) => refresh.value++);
  ref.onDispose(refresh.dispose);

  String? redirect(BuildContext context, GoRouterState st) {
    final auth = ref.read(authProvider);
    final loc = st.matchedLocation;
    if (!auth.restored) return loc == '/splash' ? null : '/splash';
    final s = auth.session;
    if (s == null) return loc == '/login' ? null : '/login';
    if (s.requiresStoreSelection || s.store == null) {
      return loc == '/stores' ? null : '/stores';
    }
    if (s.user.mustChangePassword) {
      return loc == '/change-password' ? null : '/change-password';
    }
    if (loc == '/splash' || loc == '/login') {
      // Mất mạng chỉ tra giá được bằng màn Quét (BR-64)
      return ref.read(offlineProvider) ? '/sell' : '/products';
    }
    return null;
  }

  return GoRouter(
    initialLocation: '/splash',
    refreshListenable: refresh,
    redirect: redirect,
    routes: [
      GoRoute(
        path: '/splash',
        builder: (_, _) =>
            const Scaffold(body: Center(child: CircularProgressIndicator())),
      ),
      GoRoute(path: '/login', builder: (_, _) => const LoginScreen()),
      GoRoute(path: '/stores', builder: (_, _) => const StoreSelectScreen()),
      GoRoute(
        path: '/change-password',
        builder: (_, _) => const ChangePasswordScreen(),
      ),
      GoRoute(path: '/cart', builder: (_, _) => const CartScreen()),
      GoRoute(path: '/checkout', builder: (_, _) => const CheckoutScreen()),
      GoRoute(
        path: '/checkout/success',
        builder: (_, st) => CheckoutSuccessScreen(invoice: st.extra as Invoice),
      ),
      GoRoute(
        path: '/invoices/:id',
        builder: (_, st) =>
            InvoiceDetailScreen(id: int.parse(st.pathParameters['id']!)),
      ),
      GoRoute(
        path: '/scan-lookup',
        builder: (_, _) => Scaffold(
          appBar: AppBar(title: const Text('Tra giá')),
          body: const ScanScreen(lookupOnly: true),
        ),
      ),
      GoRoute(
        path: '/scan-pick',
        builder: (_, _) => Scaffold(
          appBar: AppBar(title: const Text('Quét barcode')),
          body: const ScanScreen(pick: true),
        ),
      ),
      GoRoute(
        path: '/products/mine',
        builder: (_, _) => const MyProductsScreen(),
      ),
      GoRoute(
        path: '/products/form',
        builder: (_, st) {
          final x = st.extra as Map<String, dynamic>?;
          return ProductFormScreen(
            product: x?['product'] as Product?,
            barcode: x?['barcode'] as String?,
            canAddToCart: (x?['canAddToCart'] as bool?) ?? false,
          );
        },
      ),
      StatefulShellRoute.indexedStack(
        builder: (_, _, shell) => ShellScaffold(shell: shell),
        branches: [
          StatefulShellBranch(
            routes: [
              GoRoute(
                path: '/products',
                builder: (_, _) => const ProductsScreen(),
              ),
            ],
          ),
          StatefulShellBranch(
            routes: [
              GoRoute(path: '/sell', builder: (_, _) => const ScanScreen()),
            ],
          ),
          StatefulShellBranch(
            routes: [
              GoRoute(
                path: '/invoices',
                builder: (_, _) => const InvoicesScreen(),
              ),
            ],
          ),
          StatefulShellBranch(
            routes: [
              GoRoute(
                path: '/account',
                builder: (_, _) => const AccountScreen(),
              ),
            ],
          ),
        ],
      ),
    ],
  );
});
