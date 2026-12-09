import 'package:daqeeqa_api_client/daqeeqa_api_client.dart';
class FakeTransport implements ApiPostTransport, ApiAuthorizedPostTransport {
  Uri? last;
  Map<String,dynamic>? body;
  String? token;
  String? version;
  ApiResponse response = const ApiResponse(200, '{"service":"daqeeqa","apiVersion":"v1"}');
  @override
  Future<ApiResponse> get(Uri uri) async { last = uri; return response; }
  @override
  Future<ApiResponse> post(Uri uri, Map<String,dynamic> input) async { last = uri; body = input; return response; }
  @override
  Future<ApiResponse> authorizedGet(Uri uri, String accessToken) async { last = uri; token = accessToken; return response; }
  @override
  Future<ApiResponse> authorizedPost(Uri uri, String accessToken, Map<String,dynamic> input) async { last = uri; token = accessToken; body = input; return response; }
  @override
  Future<ApiResponse> authorizedPatch(Uri uri, String accessToken, String ifMatch, Map<String,dynamic> input) async {
    last = uri; token = accessToken; version = ifMatch; body = input; return response;
  }
}
void check(bool ok) { if (!ok) throw StateError('Contract probe failed'); }
Future<void> main() async {
  for (final consumer in ['customer','courier','admin']) {
    final transport = FakeTransport();
    final api = DaqeeqaApiClient(Uri.parse('https://example.invalid'), transport);
    final info = await api.getSystemInfo();
    check(info.service == 'daqeeqa' && info.apiVersion == 'v1');
    check(transport.last!.path == '/api/v1/system/info');
    transport.response = const ApiResponse(404, '{"title":"Not Found","status":404,"code":"http_404","traceId":"synthetic","errors":{"field":["required"]}}');
    try { await api.getSystemInfo(); throw StateError('Expected API error'); }
    on ApiException catch (e) { check(e.statusCode == 404 && e.problem?.errors['field']?.single == 'required'); }
    transport.response = const ApiResponse(200, '{"challengeId":"synthetic","expiresAt":"2026-12-09T00:00:00Z","resendAfterSeconds":60}');
    final challenge = await api.requestCustomerOtp(const CustomerOtpRequest(phone:'777123456'));
    check(challenge.resendAfterSeconds == 60);
    check(transport.last!.path == '/api/v1/auth/customer/otp/request');
    check(transport.body!['phone'] == '777123456');
    check(VerificationResult.fromJson({'registrationToken':'synthetic'}).session == null);
    transport.response = ApiResponse(200, '{"id":"synthetic","name":"Synthetic","phone":"+967777123456","email":null,"audience":"$consumer","version":"v1"}');
    final profile = await api.getOwnProfile('synthetic-access');
    check(profile.audience == consumer && transport.last!.path == '/api/v1/me' && transport.token == 'synthetic-access');
    if (consumer == 'customer') {
      await api.updateOwnProfile(const UpdateOwnProfileRequest(name:'Updated'), 'synthetic-access', '"v1"');
      check(transport.version == '"v1"' && transport.body!['name'] == 'Updated' && transport.body!.containsKey('email'));
    }
    if (consumer == 'admin') {
      transport.response = const ApiResponse(200, '{"items":[{"id":"synthetic","name":"Synthetic","maskedPhone":"+967*****3456","status":"Active","version":"v1"}],"offset":3,"hasMore":false}');
      final accounts = await api.listCustomerAccounts('synthetic-access', offset:3, pageSize:2);
      check(accounts.items.single.maskedPhone == '+967*****3456' && transport.last!.queryParameters['offset'] == '3');
      final search = await api.searchCustomerAccounts('synthetic-access',q:'محمد %',offset:3,pageSize:2);
      check(search.items.single.maskedPhone=='+967*****3456' && transport.last!.path=='/api/v1/admin/customers/search' && transport.last!.queryParameters['q']=='محمد %');

      transport.response = const ApiResponse(200, '{"id":"synthetic","name":"Synthetic","maskedPhone":"+967*****3456","status":"Blocked","version":"v2"}');
      final blocked = await api.setAccountStatus(const SetAccountStatusRequest(status:'Blocked'),'synthetic-access','synthetic','"v1"');
      check(blocked.status == 'Blocked' && transport.last!.path == '/api/v1/admin/accounts/synthetic/status' && transport.version == '"v1"');
      transport.response = const ApiResponse(200, '{"id":"synthetic","name":"Synthetic","maskedPhone":"+967*****3456","status":"Pending","version":"v3"}');
      final pending = await api.createCourierAccount(const CreateCourierRequest(name:'Synthetic',phone:'777123456',vehicleType:'motorcycle',identityNumber:'SYNTHETIC123'),'synthetic-access');
      check(pending.status == 'Pending' && transport.last!.path == '/api/v1/admin/couriers');
      check(transport.body!['identityNumber'] == 'SYNTHETIC123' && !transport.body!.containsKey('password'));
      await api.changeStaffRole(const ChangeStaffRoleRequest(role:'support'),'synthetic-access','synthetic','"v3"');
      check(transport.last!.path == '/api/v1/admin/staff/synthetic/role' && transport.body!['role']=='support');
    }
    if (consumer != 'admin') {
      transport.response = ApiResponse(200, '{"language":"ar","notificationsEnabled":true,"reduceMotion":false,"locationEnabled":${consumer == "courier" ? "false" : "null"},"version":"initial"}');
      final preferences = await api.getOwnPreferences('synthetic-access');
      check(preferences.language == 'ar' && preferences.version == 'initial' && transport.last!.path == '/api/v1/me/preferences');
      await api.updateOwnPreferences(UpdatePreferencesRequest(language:'ar',notificationsEnabled:false,reduceMotion:true,locationEnabled:consumer == 'courier' ? false : null),'synthetic-access','"initial"');
      check(transport.body!['reduceMotion'] == true && transport.version == '"initial"');
    }
    if (consumer == 'admin') {
      transport.response = const ApiResponse(200, '{"id":"synthetic","name":"Synthetic","maskedPhone":"+967*****3456","status":"Active","version":"v1","roles":["supervisor"]}');
      final staff = await api.getStaffAccount('synthetic-access','synthetic');
      check(staff.roles.single == 'supervisor' && transport.last!.path == '/api/v1/admin/staff/synthetic');
      transport.response = const ApiResponse(200, '{"items":[{"id":"synthetic","name":"Synthetic","maskedPhone":"+967*****3456","status":"Active","version":"v1","roles":["supervisor"]}],"offset":2,"hasMore":false}');
      final staffRoles=await api.listStaffAccountsWithRoles('synthetic-access',offset:2);
      check(staffRoles.items.single.roles.single=='supervisor' && transport.last!.path=='/api/v1/admin/staff/roles' && transport.last!.queryParameters['offset']=='2');

      transport.response = const ApiResponse(200, '{"id":"synthetic","name":"Synthetic","maskedPhone":"+967*****3456","status":"Active","version":"v1","roles":["customer"]}');
      final customer = await api.getCustomerAccount('synthetic-access','synthetic');
      check(customer.roles.single == 'customer' && transport.last!.path == '/api/v1/admin/customers/synthetic');
    }
    if (consumer == 'admin') {
      transport.response = const ApiResponse(200, '{"userId":"synthetic","name":"Synthetic","vehicleType":"motorcycle","maskedIdentityNumber":"****23","reviewStatus":"Pending","accountStatus":"Pending","version":"v2"}');
      final reopened = await api.reopenCourierReview(const ReopenCourierReviewRequest(reopen:true),'synthetic-access','synthetic','"v1"');
      check(reopened.reviewStatus == 'Pending' && reopened.accountStatus == 'Pending');
      check(transport.last!.path == '/api/v1/admin/couriers/synthetic/review/reopen' && transport.body!['reopen'] == true && transport.version == '"v1"');
    }
    if (consumer == 'admin') {
      transport.response = const ApiResponse(200, '{"id":"synthetic","name":"Synthetic","maskedPhone":"+967*****3456","status":"Pending","version":"v2"}');
      final restored = await api.restorePendingCourier(const RestorePendingCourierRequest(restore:true),'synthetic-access','synthetic','"v1"');
      check(restored.status == 'Pending' && transport.last!.path == '/api/v1/admin/couriers/synthetic/restore-pending');
      check(transport.version == '"v1"' && transport.body!['restore'] == true);
    }
    if (consumer == 'customer') {
      transport.response = const ApiResponse(200, '{"items":[{"id":"synthetic","name":"Synthetic","address":null,"isOpenNow":true}],"offset":0,"hasMore":false}');
      final restaurants = await api.listRestaurants('synthetic-access',q:'برجر %',pageSize:10);
      check(restaurants.items.single.isOpenNow && transport.last!.queryParameters['q']=='برجر %' && transport.last!.queryParameters['pageSize']=='10');
      transport.response = const ApiResponse(200, '{"items":[{"id":"synthetic","restaurantId":"r","categoryId":"c","name":"Meal","description":null,"amountMinor":1200,"currency":"YER","isAvailable":true}],"offset":0,"hasMore":false}');
      final meals = await api.listRestaurantMeals('synthetic-access','r',q:'meal',categoryId:'c');
      check(meals.items.single.amountMinor==1200 && transport.last!.path=='/api/v1/restaurants/r/meals' && transport.last!.queryParameters['categoryId']=='c');
      await api.searchMeals('synthetic-access',q:'meal');
      check(transport.last!.path=='/api/v1/meals');
      transport.response = const ApiResponse(200, '{"meal":{"id":"synthetic","restaurantId":"r","categoryId":"c","name":"Meal","description":null,"amountMinor":1200,"currency":"YER","isAvailable":true},"groups":[],"canSelectRequiredOptions":true}');
      final detail = await api.getMeal('synthetic-access','synthetic');
      check(detail.canSelectRequiredOptions && transport.last!.path=='/api/v1/meals/synthetic');
    }
    if (consumer == 'admin') {
      transport.response = const ApiResponse(200, '{"items":[{"id":"synthetic","name":"Synthetic","address":null,"status":"Draft","version":"v1"}],"offset":2,"hasMore":false}');
      final restaurants = await api.listAdminRestaurants('synthetic-access',q:'مطعم %',offset:2);
      check(restaurants.items.single.status=='Draft' && transport.last!.queryParameters['q']=='مطعم %' && transport.last!.queryParameters['offset']=='2');
      transport.response = const ApiResponse(200, '{"items":[{"id":"synthetic","name":"Synthetic","sortOrder":0,"isActive":false,"version":"v1"}],"offset":0,"hasMore":false}');
      check(!(await api.listAdminCategories('synthetic-access')).items.single.isActive);
      transport.response = const ApiResponse(200, '{"items":[{"id":"m","restaurantId":"r","name":"Synthetic","isActive":false,"version":"v1"}],"offset":0,"hasMore":false}');
      check((await api.listAdminRestaurantMenus('synthetic-access','r')).items.single.restaurantId=='r');
      check(transport.last!.path=='/api/v1/admin/restaurants/r/menus');
      transport.response = const ApiResponse(200, '{"items":[{"id":"m","restaurantId":"r","menuId":"menu","categoryId":"c","name":"Synthetic","amountMinor":1200,"currency":"YER","isAvailable":false,"version":"v1"}],"offset":0,"hasMore":false}');
      final meals=await api.listAdminMeals('synthetic-access',restaurantId:'r',categoryId:'c');
      check(meals.items.single.amountMinor==1200 && transport.last!.queryParameters['restaurantId']=='r' && transport.last!.queryParameters['categoryId']=='c');
      transport.response = const ApiResponse(200, '{"id":"r","name":"Synthetic","phone":null,"address":null,"status":"Closed","version":"v1","hours":[{"day":6,"startMinute":1200,"endMinute":120}]}');
      check((await api.getAdminRestaurant('synthetic-access','r')).hours.single.day==6);
      transport.response = const ApiResponse(200, '{"id":"c","name":"Synthetic","sortOrder":0,"isActive":false,"version":"v1"}');
      check((await api.getAdminCategory('synthetic-access','c')).version=='v1');
      transport.response = const ApiResponse(200, '{"id":"menu","restaurantId":"r","name":"Synthetic","isActive":false,"version":"v1"}');
      check((await api.getAdminMenu('synthetic-access','menu')).restaurantId=='r');
      transport.response = const ApiResponse(200, '{"id":"m","menuId":"menu","categoryId":"c","name":"Synthetic","description":null,"amountMinor":1200,"currency":"YER","isAvailable":false,"version":"v1","groups":[]}');
      check((await api.getAdminMeal('synthetic-access','m')).version=='v1' && transport.last!.path=='/api/v1/admin/meals/m');
    }
    print('$consumer consumer probe passed');
  }
  check(Money.fromJson({'amountMinor': 9000000000, 'currency':'YER'}).amountMinor == 9000000000);
  check(GeoPoint.fromJson({'latitude':12,'longitude':45.5}).latitude == 12.0);
}
