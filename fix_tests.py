import os, glob, re

for filepath in glob.glob('tests/Venue.Application.Tests/Queries/*QueryHandlerTests.cs'):
    with open(filepath, 'r', encoding='utf-8') as f:
        content = f.read()

    # Skip files that don't instantiate a handler with a scope guard
    if 'OperationalScopeGuardTestDouble.Allow()' not in content:
        continue

    # 1. Add fields
    handler_match = re.search(r'private readonly (Get\w+QueryHandler) _handler;', content)
    if not handler_match:
        continue
    handler_name = handler_match.group(1)
    
    fields = """    private readonly IOperationalScopeAccessResolver _scope = Substitute.For<IOperationalScopeAccessResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();"""
    
    if '_scope = Substitute.For' not in content:
        content = content.replace(
            f'private readonly {handler_name} _handler;',
            f'{fields}\n    private readonly {handler_name} _handler;'
        )

    # 2. Replace TestDouble with _scope, _currentUser
    content = content.replace('VenueOperationalScopeGuardTestDouble.Allow()', '_scope, _currentUser')
    content = content.replace('FacilityOperationalScopeGuardTestDouble.Allow()', '_scope, _currentUser')

    # 3. Add allowedIds to GetPagedAsync mock setups and verifications
    # We want to insert `Arg.Any<IReadOnlyCollection<Guid>?>(), ` before the CancellationToken parameter.
    # We will match `GetPagedAsync` up to `CancellationToken` and insert.
    content = re.sub(
        r'(GetPagedAsync\([\s\S]*?)(Arg\.Any<CancellationToken>\(\)|CancellationToken\.None)',
        r'\1Arg.Any<IReadOnlyCollection<Guid>?>(), \2',
        content
    )

    with open(filepath, 'w', encoding='utf-8') as f:
        f.write(content)

print("Tests patched cleanly!")
