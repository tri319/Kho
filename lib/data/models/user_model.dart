class UserModel {
  final int id;
  final String email;
  final String name;
  final String role;
  final String? pictureUrl;
  final DateTime? createdAt;

  UserModel({
    required this.id,
    required this.email,
    required this.name,
    required this.role,
    this.pictureUrl,
    this.createdAt,
  });

  bool get isAdmin => role.toLowerCase() == 'admin';

  factory UserModel.fromMap(Map<String, dynamic> map) {
    return UserModel(
      id: map['id'] as int,
      email: map['email'] as String? ?? '',
      name: map['name'] as String? ?? '',
      role: map['role'] as String? ?? 'Employee',
      pictureUrl: map['pictureUrl'] as String?,
      createdAt: map['createdAt'] != null ? DateTime.tryParse(map['createdAt']) : null,
    );
  }

  Map<String, dynamic> toMap() {
    return {
      'id': id,
      'email': email,
      'name': name,
      'role': role,
      'pictureUrl': pictureUrl,
      'createdAt': createdAt?.toIso8601String(),
    };
  }
}
