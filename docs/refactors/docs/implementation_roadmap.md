# Enterprise ERP Implementation Roadmap

> **Project**: Contract Management System → Enterprise ERP  
> **Duration**: 12 weeks  
> **Team Size**: Assumes 1-2 developers

---

## Executive Timeline

```mermaid
gantt
    title Enterprise ERP Implementation
    dateFormat  YYYY-MM-DD
    section Backend
    Permission Entities       :b1, 2026-01-27, 1w
    Permission Service        :b2, after b1, 1w
    Service Refactoring P0    :b3, after b2, 2w
    Service Refactoring P1    :b4, after b3, 1w
    Controller Updates        :b5, after b3, 1w
    Audit Enhancement         :b6, after b5, 1w
    
    section Frontend
    Permission Provider       :f1, after b2, 1w
    API Error Handling        :f2, after f1, 3d
    GenericCrudView Updates   :f3, after f1, 1w
    View Updates              :f4, after f3, 1w
    Detail Views              :f5, after f4, 1w
    
    section Testing
    Integration Testing       :t1, after b6, 1w
    User Acceptance Testing   :t2, after t1, 1w
    
    section Documentation
    API Docs                  :d1, after b6, 3d
    User Guide                :d2, after t2, 3d
```

---

## Week-by-Week Plan

### Week 1: Backend Permission Foundation

| Day | Task | Deliverable |
|-----|------|-------------|
| Mon | Create Permission entity with Resource/Action/Scope | [Permission.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Domain/Entities/Authentication/Permission.cs) |
| Tue | Create RolePermission junction entity | `RolePermission.cs` |
| Wed | Modify Role entity (add SiteId, IsSystemRole) | Updated [Role.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Domain/Entities/Authentication/Role.cs) |
| Wed | Modify AdminRole entity (add scope, expiration) | Updated [AdminRole.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Domain/Entities/References/AdminRole.cs) |
| Thu | Create database migration | Migration script |
| Fri | Run migration, seed initial permissions | 80+ permissions seeded |

**Milestone**: ✅ New permission schema in database

### Week 2: Backend Permission Service

| Day | Task | Deliverable |
|-----|------|-------------|
| Mon | Create ISiteHierarchyService interface | `ISiteHierarchyService.cs` |
| Mon | Implement SiteHierarchyService | `SiteHierarchyService.cs` |
| Tue | Create IPermissionService interface | `IPermissionService.cs` |
| Wed | Implement PermissionService with caching | `PermissionService.cs` |
| Thu | Create PermissionRequiredAttribute | `PermissionRequiredAttribute.cs` |
| Thu | Create PermissionRequiredFilter | `PermissionRequiredFilter.cs` |
| Fri | Register services in DI container | Updated [InfrastructureServiceRegistration.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Infrastructure/InfrastructureServiceRegistration.cs) |
| Fri | Unit tests for PermissionService | `PermissionServiceTests.cs` |

**Milestone**: ✅ Permission checking infrastructure ready

### Week 3: Backend Service Refactoring (P0 - Part 1)

| Day | Task | Deliverable |
|-----|------|-------------|
| Mon | Refactor AdminService (add CurrentUser, permissions) | Updated [AdminService.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Infrastructure/Services/AdminService.cs) |
| Mon | Update AdminsController with PermissionRequired | Updated [AdminsController.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/WebAPI/Controllers/AdminsController.cs) |
| Tue | Refactor RoleService | Updated `RoleService.cs` |
| Tue | Update RolesController | Updated `RolesController.cs` |
| Wed | Refactor ContractService (scope filtering) | Updated [ContractService.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Infrastructure/Services/ContractService/ContractService.cs) |
| Wed | Update ContractController | Updated [ContractController.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/WebAPI/Controllers/ContractController/ContractController.cs) |
| Thu | Refactor InvoiceService | Updated [InvoiceService.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Infrastructure/Services/InvoiceService/InvoiceService.cs) |
| Thu | Update InvoiceController | Updated `InvoiceController.cs` |
| Fri | Integration tests for P0 services | `ServiceIntegrationTests.cs` |

**Milestone**: ✅ Critical services (Admin, Role, Contract, Invoice) secured

### Week 4: Backend Service Refactoring (P0 - Part 2)

| Day | Task | Deliverable |
|-----|------|-------------|
| Mon | Refactor InvoiceItemService | Updated [InvoiceItemService.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Infrastructure/Services/InvoiceItemService/InvoiceItemService.cs) |
| Mon | Update InvoiceItemController | Updated `InvoiceItemController.cs` |
| Tue | Refactor InvoiceItemDeliveryService | Updated service |
| Tue | Update InvoiceItemDeliveryController | Updated controller |
| Wed | Integration tests | Additional tests |
| Thu | Refactor VendorService | Updated [VendorService.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Infrastructure/Services/VendorService/VendorService.cs) |
| Thu | Update VendorsController | Updated [VendorsController.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/WebAPI/Controllers/VendorsController/VendorsController.cs) |
| Fri | Refactor SiteService (complete scope logic) | Updated [SiteService.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Infrastructure/Services/SiteService/SiteService.cs) |

**Milestone**: ✅ All P0 + P1 priority services complete

### Week 5: Backend P1/P2 Services & Controllers

| Day | Task | Deliverable |
|-----|------|-------------|
| Mon | Refactor ProductService | Updated service |
| Mon | Refactor SiteProductLocationService | Updated service |
| Tue | Refactor WarehouseLocationService | Updated service |
| Wed | Refactor MilitaryPersonService, CivilianService | Updated services |
| Thu | Update all remaining controllers with PermissionRequired | Updated controllers |
| Fri | Complete controller audit | All 32 controllers updated |

**Milestone**: ✅ All services and controllers secured

### Week 6: Frontend Permission Infrastructure

| Day | Task | Deliverable |
|-----|------|-------------|
| Mon | Create permission types | `types/permissions.ts` |
| Mon | Create PermissionProvider | `providers/permission-provider.tsx` |
| Tue | Update provider hierarchy in layout | Updated [app/layout.tsx](file:///e:/Contract-Management-System-Project/Contract-Management-System-Frontend/app/layout.tsx) |
| Tue | Update User interface with permissions | Updated [auth.service.ts](file:///e:/Contract-Management-System-Project/Contract-Management-System-Frontend/services/auth.service.ts) |
| Wed | Add 403 handling to ApiService | Updated [api.service.ts](file:///e:/Contract-Management-System-Project/Contract-Management-System-Frontend/services/api.service.ts) |
| Wed | Create PermissionDeniedError | Error class |
| Thu | Add resource to CrudConfig interface | Updated [generic-crud-view.tsx](file:///e:/Contract-Management-System-Project/Contract-Management-System-Frontend/components/ui/generic-crud-view.tsx) |
| Thu | Implement permission filtering in GenericCrudView | Updated component |
| Fri | Test with mock permissions | Manual testing |

**Milestone**: ✅ Frontend permission infrastructure ready

### Week 7: Backend Audit Enhancement

| Day | Task | Deliverable |
|-----|------|-------------|
| Mon | Enhance AuditLog entity | Updated [AuditLog.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Domain/Entities/Common/AuditLog.cs) |
| Mon | Create database migration for new columns | Migration script |
| Tue | Create AuditContextAccessor | `AuditContextAccessor.cs` |
| Tue | Create AuditMiddleware | `AuditMiddleware.cs` |
| Wed | Update SaveChangesAsync to use AuditContext | Updated [ApplicationDBContext.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Infrastructure/Context/ApplicationDBContext.cs) |
| Thu | Create AuditService with hierarchical visibility | `AuditService.cs` |
| Thu | Create audit-related permissions | Seed data |
| Fri | Create AuditController | `AuditController.cs` |

**Milestone**: ✅ Enhanced audit system with hierarchical visibility

### Week 8: Frontend View Updates

| Day | Task | Deliverable |
|-----|------|-------------|
| Mon | Update contracts-view, invoices-view | Add resource config |
| Mon | Update invoice-items-view | Add resource config |
| Tue | Update vendors-view, sites-view, products-view | Add resource config |
| Wed | Update admin views (admins, roles, permissions) | Add resource config |
| Thu | Update HR views (military, civilian) | Add resource config |
| Thu | Update remaining reference views | Add resource config |
| Fri | Manual testing of all views | Test report |

**Milestone**: ✅ All 38 views permission-aware

### Week 9: Frontend Detail Views & Forms

| Day | Task | Deliverable |
|-----|------|-------------|
| Mon | Update contract-detail-view | Permission checks |
| Mon | Update invoice-detail-view | Permission checks |
| Tue | Update invoice-item-detail-view | Permission checks |
| Tue | Update invoice-item-delivery-detail-view | Permission checks |
| Wed | Update role-detail-view | Permission checks |
| Thu | Update GenericForm with field restrictions | Updated component |
| Fri | Update forms across all views | Forms updated |

**Milestone**: ✅ All detail views and forms permission-aware

### Week 10: Integration Testing

| Day | Task | Deliverable |
|-----|------|-------------|
| Mon | End-to-end test: System Admin flow | Test report |
| Tue | End-to-end test: Tenant Admin flow | Test report |
| Wed | End-to-end test: Site Admin flow | Test report |
| Thu | End-to-end test: Regular User flow | Test report |
| Fri | Bug fixes from testing | Bug fix commits |

**Milestone**: ✅ All user roles tested end-to-end

### Week 11: User Acceptance Testing

| Day | Task | Deliverable |
|-----|------|-------------|
| Mon | Deploy to staging environment | Staging deployment |
| Tue | Create test accounts for each role | Test accounts |
| Wed-Thu | User testing with real scenarios | Feedback collection |
| Fri | Bug fixes and adjustments | Bug fix commits |

**Milestone**: ✅ User acceptance complete

### Week 12: Documentation & Finalization

| Day | Task | Deliverable |
|-----|------|-------------|
| Mon | Update API documentation (Swagger) | Updated Swagger |
| Tue | Create permission matrix documentation | Permission docs |
| Wed | Create admin guide for permission management | Admin guide |
| Thu | Create user guide | User guide |
| Fri | Production deployment preparation | Release checklist |

**Milestone**: ✅ Documentation complete, ready for production

---

## Dependencies

```mermaid
graph LR
    B1[Permission Entities] --> B2[Permission Service]
    B2 --> B3[Service Refactoring]
    B2 --> F1[Frontend Permission Provider]
    B3 --> B4[Controller Updates]
    F1 --> F2[GenericCrudView Updates]
    F2 --> F3[View Updates]
    B4 --> B5[Audit Enhancement]
    F3 --> F4[Detail Views]
    B5 --> T1[Integration Testing]
    F4 --> T1
    T1 --> T2[UAT]
    T2 --> D1[Documentation]
```

---

## Risk Mitigation

| Risk | Probability | Impact | Mitigation |
|------|-------------|--------|------------|
| Backend permission check breaks existing functionality | Medium | High | Run full regression tests after each service update |
| Frontend shows wrong buttons | Low | Medium | Manual testing with different user roles |
| Performance degradation from permission checks | Low | Medium | Add caching to PermissionService |
| Database migration fails | Low | High | Test migration on copy of production data |
| Users locked out after deployment | Medium | High | Keep bypass mechanism for emergency access |

---

## Rollback Plan

1. **Database**: Keep backup before migrations
2. **Backend**: Deploy in stages, monitor error rates
3. **Frontend**: Feature flag for new permission checks
4. **Emergency**: Super admin bypass mechanism

---

## Success Criteria

| Criteria | Metric | Target |
|----------|--------|--------|
| All services inject CurrentUser | Count | 49/49 |
| All controllers use PermissionRequired | Count | 32/32 |
| All views have resource config | Count | 38/38 |
| 403 returned for unauthorized | Test pass rate | 100% |
| Data filtering works correctly | Test pass rate | 100% |
| Audit logs have SiteId | Percentage | 100% |
| No regression in existing functionality | Bug count | 0 critical |

---

## Resource Requirements

| Phase | Developer Hours | Description |
|-------|-----------------|-------------|
| Week 1-2 | 80 | Permission foundation |
| Week 3-5 | 120 | Service refactoring |
| Week 6 | 40 | Frontend infrastructure |
| Week 7 | 40 | Audit enhancement |
| Week 8-9 | 80 | Frontend views/forms |
| Week 10-12 | 80 | Testing & documentation |
| **Total** | **440 hours** | ~11 weeks at 40h/week |

---

## Post-Implementation

After completion:
1. Monitor error logs for 403 spikes
2. Review audit logs for anomalies
3. Collect user feedback on permission UX
4. Plan Phase 2: Modular architecture refactoring
