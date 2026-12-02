import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import 'core/router.dart';
import 'core/theme.dart';
import 'features/offline/catalog_controller.dart';

void main() {
  runApp(const ProviderScope(child: GroceryApp()));
}

class GroceryApp extends ConsumerStatefulWidget {
  const GroceryApp({super.key});

  @override
  ConsumerState<GroceryApp> createState() => _GroceryAppState();
}

class _GroceryAppState extends ConsumerState<GroceryApp>
    with WidgetsBindingObserver {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    super.dispose();
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed) {
      ref.read(catalogProvider.notifier).onResumed();
    }
  }

  @override
  Widget build(BuildContext context) {
    // Giữ bộ điều khiển danh mục offline sống suốt phiên làm việc.
    ref.watch(catalogProvider.select((_) => 0));
    return MaterialApp.router(
      title: 'Tạp Hoá VV',
      theme: buildAppTheme(),
      themeMode: ThemeMode.light,
      locale: const Locale('vi'),
      supportedLocales: const [Locale('vi')],
      localizationsDelegates: GlobalMaterialLocalizations.delegates,
      routerConfig: ref.watch(routerProvider),
    );
  }
}
