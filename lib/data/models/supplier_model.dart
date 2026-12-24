class SupplierModel {
  final int? id;
  final String name;
  final String phone;
  final String? address;
  final String? email;

  SupplierModel({
    this.id,
    required this.name,
    required this.phone,
    this.address,
    this.email,
  });

  Map<String, dynamic> toMap() {
    return {
      if (id != null) 'id': id,
      'name': name,
      'phone': phone,
      'address': address,
      'email': email,
    };
  }

  factory SupplierModel.fromMap(Map<String, dynamic> map) {
    return SupplierModel(
      id: (map['id'] as num?)?.toInt(),
      name: map['name'] as String? ?? '',
      phone: map['phone'] as String? ?? '',
      address: map['address'] as String?,
      email: map['email'] as String?,
    );
  }

  SupplierModel copyWith({
    int? id,
    String? name,
    String? phone,
    String? address,
    String? email,
  }) {
    return SupplierModel(
      id: id ?? this.id,
      name: name ?? this.name,
      phone: phone ?? this.phone,
      address: address ?? this.address,
      email: email ?? this.email,
    );
  }
}
