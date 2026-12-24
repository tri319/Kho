import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/date_symbol_data_local.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'core/constants/api_constants.dart';
import 'core/theme/app_theme.dart';
import 'core/widgets/glass_widgets.dart';
import 'features/main_layout.dart';
import 'features/auth/providers/auth_provider.dart';
import 'features/auth/screens/biometric_lock_screen.dart';
import 'features/auth/screens/login_screen.dart';

void main() async {
  WidgetsFlutterBinding.ensureInitialized();
  await initializeDateFormatting('vi_VN', null);

  // Khôi phục máy chủ ưu tiên đã lưu trước đó nếu có
  final prefs = await SharedPreferences.getInstance();
  final savedHost = prefs.getString('preferred_server_host');
  if (savedHost != null && savedHost.isNotEmpty) {
    ApiConstants.activeHost = savedHost;
  }

  runApp(
    // Bọc toàn bộ ứng dụng bằng ProviderScope để Riverpod hoạt động
    const ProviderScope(
      child: MyApp(),
    ),
  );
}

class MyApp extends ConsumerStatefulWidget {
  const MyApp({super.key});

  @override
  ConsumerState<MyApp> createState() => _MyAppState();
}

class _MyAppState extends ConsumerState<MyApp> {
  static const Duration _autoLockGrace = Duration(seconds: 30);
  late final AppLifecycleListener _lifecycleListener;
  DateTime? _backgroundedAt;

  @override
  void initState() {
    super.initState();
    _lifecycleListener = AppLifecycleListener(
      onPause: () {
        _backgroundedAt = DateTime.now();
      },
      onResume: () {
        final pausedAt = _backgroundedAt;
        _backgroundedAt = null;
        if (pausedAt != null &&
            DateTime.now().difference(pausedAt) >= _autoLockGrace) {
          ref.read(authProvider.notifier).lockAppNow();
        }
      },
    );
  }

  @override
  void dispose() {
    _lifecycleListener.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final authState = ref.watch(authProvider);

    return MaterialApp(
      title: 'KhoXR • Quản Lý Kho & Đơn Hàng',
      debugShowCheckedModeBanner: false,
      theme: AppTheme.lightTheme,
      home: authState.isLoading
          ? const GlassSpatialBackground(
              child: Scaffold(
                backgroundColor: Colors.transparent,
                body: Center(child: CircularProgressIndicator()),
              ),
            )
          : (authState.isAuthenticated
              ? (authState.isBiometricLocked
                  ? const BiometricLockScreen()
                  : const MainLayout())
              : const LoginScreen()),
    );
  }
}
