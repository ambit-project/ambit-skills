-- As an administrator. Anna and Piotr sell, Ewa sees everything, Jan has no permission.
delete from auth.user_permissions;
insert into auth.user_permissions (user_id, permission) values
    ('00000000-0000-0000-0000-00000000000a', 'shop.manage'),
    ('00000000-0000-0000-0000-00000000000b', 'shop.manage'),
    ('00000000-0000-0000-0000-00000000000c', 'shop.manage'),
    ('00000000-0000-0000-0000-00000000000c', 'shop.all');
