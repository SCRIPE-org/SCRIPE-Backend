# Menu System

> Dynamic navigation with permission-based visibility, drag-drop reorder, and user/tenant overrides.

---

## Overview

The menu system provides dynamic, hierarchical navigation that adapts to each admin's roles and permissions. Menus are structured as a tree (parent → children), can be reordered via drag-and-drop, and support visibility overrides at both the role, user, and tenant level.

---

## Architecture

```mermaid
flowchart TB
    subgraph "Data"
        MI[MenuItem] --> RMI[RoleMenuItem<br/>visibility per role]
        MI --> TMO[TenantMenuOverride<br/>per-tenant customization]
    end
    
    subgraph "Resolution"
        MyMenu[GET /menus/my]
        MyMenu --> Filter1[Filter by role visibility]
        Filter1 --> Filter2[Apply tenant overrides]
        Filter2 --> Filter3[Apply user overrides]
        Filter3 --> Result[Final menu tree]
    end
```

---

## API Endpoints

| Method | Route | Permission | Description |
|--------|-------|------------|-------------|
| `GET` | `/api/menus` | `menus.view` | All menu items (admin view) |
| `GET` | `/api/menus/my` | — | My filtered menu (resolved) |
| `GET` | `/api/menus/my/overrides` | — | My override config |
| `POST` | `/api/menus` | `menus.create` | Create menu item |
| `PUT` | `/api/menus/{id}` | `menus.update` | Update menu item |
| `DELETE` | `/api/menus/{id}` | `menus.delete` | Delete menu item |
| `POST` | `/api/menus/reorder` | `menus.update` | Reorder items (list of ID + order + parentId) |
| `POST` | `/api/menus/visibility` | `menus.update` | Set role ↔ menu item visibility |
| `POST` | `/api/menus/overrides` | — | Save user/tenant override |
| `DELETE` | `/api/menus/overrides/{id}` | — | Delete override |

---

## Backend Implementation

### MenuItem Entity

| Field | Description |
|-------|-------------|
| `Title` | Display name (localized: `TitleAr`, `TitleEn`) |
| `Icon` | Icon identifier (e.g., `Users`, `Settings`) |
| `Route` | URL path (e.g., `/admins`, `/tenants`) |
| `ParentMenuItemId` | Parent for nesting (null = root) |
| `Order` | Sort position within siblings |
| `RequiredPermission` | Permission needed to see this item |
| `IsActive` | Whether the item is currently active |

### Menu Resolution (GET /my)

The "my menu" endpoint resolves the final menu tree for the current admin:

1. **Fetch all menu items** (active only)
2. **Filter by role visibility**: Check `RoleMenuItem` records — if any of the admin's roles has `IsVisible = true` for this item, include it
3. **Check permission**: If `RequiredPermission` is set, verify the admin has it
4. **Apply tenant overrides**: Check `TenantMenuOverride` for the admin's tenant — can override title, icon, order, visibility
5. **Apply user overrides**: Check for user-specific overrides (e.g., pinned/hidden items)
6. **Build tree**: Arrange into nested parent → children structure

### Reorder

Reorder accepts a flat list of `{ id, order, parentId }` and updates all items in a batch:

```csharp
public record ReorderItemDto(string Id, int Order, string? ParentMenuItemId);
```

This allows drag-and-drop to also change parent (move item to different section).

### Override Scopes

| Scope | Description |
|-------|-------------|
| `User` | Individual admin customization (pin/hide items) |
| `Tenant` | Tenant-wide customization (rebrand menu items) |

Override fields: `Title`, `Icon`, `Order`, `IsHidden`

---

## Frontend Integration

### Module Structure

```
modules/system/menus/
├── src/
│   ├── domain/entities/        # MenuItem entity
│   ├── data/repositories/      # MenuRepository
│   └── presentation/
│       ├── viewmodels/
│       │   └── useMenuManagementViewModel.ts
│       ├── views/
│       │   └── MenuManagementView.tsx
│       └── components/
│           ├── MenuTree.tsx           # Drag-drop tree
│           ├── MenuItemForm.tsx       # Create/edit dialog
│           └── RoleVisibilityDialog.tsx
```

### Sidebar Integration

The sidebar uses the resolved menu from `GET /menus/my`:

```typescript
const { data: myMenu } = useQuery({
    queryKey: ['my-menu'],
    queryFn: () => menuRepo.getMyMenu(),
});
```

Each menu item renders with: icon, localized title, permission gate, and active route highlighting.

---

## Related Features

- [Permission System](permission-system.md) — Menu items gated by permissions
- [Tenant Management](tenant-management.md) — Tenant-level menu overrides
- [Role Management](role-management.md) — Role-level menu visibility
