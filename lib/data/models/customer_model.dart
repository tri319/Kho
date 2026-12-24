class CustomerModel {
  final int? id;
  final String name;
  final String phone;
  final String? address;
  final String? email;
  final double totalPurchased;

  CustomerModel({
    this.id,
    required this.name,
    required this.phone,
    this.address,
    this.email,
    this.totalPurchased = 0.0,
  });

  Map<String, dynamic> toMap() {
    return {
      if (id != null) 'id': id,
      'name': name,
      'phone': phone,
      'address': address,
      'email': email,
      'totalPurchased': totalPurchased,
    };
  }

  factory CustomerModel.fromMap(Map<String, dynamic> map) {
    return CustomerModel(
      id: (map['id'] as num?)?.toInt(),
      name: map['name'] as String? ?? '',
      phone: map['phone'] as String? ?? '',
      address: map['address'] as String?,
      email: map['email'] as String?,
      totalPurchased: (map['totalPurchased'] as num?)?.toDouble() ?? 0.0,
    );
  }

  CustomerModel copyWith({
    int? id,
    String? name,
    String? phone,
    String? address,
    String? email,
    double? totalPurchased,
  }) {
    return CustomerModel(
      id: id ?? this.id,
      name: name ?? this.name,
      phone: phone ?? this.phone,
      address: address ?? this.address,
      email: email ?? this.email,
      totalPurchased: totalPurchased ?? this.totalPurchased,
    );
  }
}
