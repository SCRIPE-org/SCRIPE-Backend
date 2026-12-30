using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Services;
using Xunit;

namespace Core.Application.Tests;

/// <summary>
/// Tests the real dispatcher, not a substitute of it.
///
/// <para>
/// Added because mutation testing showed that making <c>CanAnswerFor</c> return <c>true</c>
/// unconditionally survived the entire suite: every test that cares about it substitutes
/// <see cref="IEntityExistenceRegistry"/>, so the implementation had no coverage at all. That matters
/// because <c>CanAnswerFor</c> is what lets <see cref="IEntityReadAuthorizer"/> distinguish a
/// split-deployment composition gap from a genuine miss — an always-true version reports every
/// unresolvable entity type as a plain not-found, and the operator never learns their host is missing
/// a module.
/// </para>
/// </summary>
public class EntityExistenceRegistryTests
{
    private const string Key = "hrms.staff-member";

    private static EntityExistenceRegistry Registry(params IEntityExistenceChecker[] checkers) =>
        new(checkers);

    // ── CanAnswerFor ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public void CanAnswerFor_is_true_for_a_key_some_checker_handles()
    {
        Registry(new FakeChecker(Key)).CanAnswerFor(Key).Should().BeTrue();
    }

    [Fact]
    public void CanAnswerFor_is_false_when_no_checker_handles_the_key()
    {
        Registry(new FakeChecker("contacts.person")).CanAnswerFor(Key).Should().BeFalse();
    }

    [Fact]
    public void CanAnswerFor_is_false_when_no_checkers_are_registered_at_all()
    {
        // The split-deployment case: nothing composed into this host can resolve anything.
        Registry().CanAnswerFor(Key).Should().BeFalse();
    }

    [Theory]
    [InlineData("HRMS.Staff-Member")]
    [InlineData("hrms.STAFF-MEMBER")]
    public void CanAnswerFor_ignores_key_casing_to_match_how_dispatch_resolves(string key)
    {
        // Must agree with ExistsAsync's own OrdinalIgnoreCase lookup. If these two disagreed, a
        // mixed-case key would report as answerable and then resolve nothing, which reads as a
        // missing row rather than as the casing bug it is.
        Registry(new FakeChecker(Key)).CanAnswerFor(key).Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void CanAnswerFor_is_false_for_a_blank_key(string? key)
    {
        Registry(new FakeChecker(Key)).CanAnswerFor(key!).Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void CanAnswerFor_refuses_a_blank_key_even_if_a_checker_wrongly_declares_one(
        string blank
    )
    {
        // Mutation testing showed the blank-key guard was unobservable against a well-behaved
        // checker: no real checker declares an empty HandledKeys entry, so removing the guard changed
        // nothing the tests could see.
        //
        // It is not redundant though, and this is the case that proves it. IEntityTypeRegistry.Register
        // validates its permission resource non-empty, but IEntityExistenceChecker.HandledKeys is a
        // plain list with NO validation at all -- a module can declare "" and nothing stops it. Without
        // the guard, that one misdeclared entry would make the registry claim it can resolve every
        // blank key, and IEntityReadAuthorizer would then report a composition gap as a genuine
        // not-found for anything that reached it with an empty type.
        Registry(new FakeChecker(blank)).CanAnswerFor(blank).Should().BeFalse();
    }

    [Fact]
    public void CanAnswerFor_searches_every_registered_checker_not_just_the_first()
    {
        Registry(new FakeChecker("contacts.person"), new FakeChecker(Key))
            .CanAnswerFor(Key)
            .Should()
            .BeTrue();
    }

    // ── The existing dispatch behaviour, pinned alongside ────────────────────────────────────

    [Fact]
    public async Task ExistsAsync_dispatches_to_the_checker_that_handles_the_key()
    {
        var wrong = new FakeChecker("contacts.person", exists: true);
        var right = new FakeChecker(Key, exists: true);

        (await Registry(wrong, right).ExistsAsync(Key, Guid.NewGuid(), null, default))
            .Should()
            .BeTrue();

        right.Calls.Should().Be(1);
        wrong.Calls.Should().Be(0);
    }

    [Fact]
    public async Task ExistsAsync_answers_false_for_an_unhandled_key()
    {
        // Deliberately an answer rather than an error -- false is the closed answer to "does this
        // exist". It is also why CanAnswerFor has to exist separately: this same false covers
        // "no checker" and "no row", which are different problems.
        (
            await Registry(new FakeChecker("contacts.person"))
                .ExistsAsync(Key, Guid.NewGuid(), null, default)
        )
            .Should()
            .BeFalse();
    }

    [Fact]
    public async Task ExistsAsync_answers_false_for_an_empty_id_without_dispatching()
    {
        var checker = new FakeChecker(Key, exists: true);

        (await Registry(checker).ExistsAsync(Key, Guid.Empty, null, default)).Should().BeFalse();
        checker.Calls.Should().Be(0);
    }

    [Fact]
    public async Task ExistsBatchAsync_returns_an_empty_set_for_an_unhandled_key()
    {
        var result = await Registry(new FakeChecker("contacts.person"))
            .ExistsBatchAsync(Key, [Guid.NewGuid()], null, default);

        result.Should().BeEmpty();
    }

    private sealed class FakeChecker : IEntityExistenceChecker
    {
        private readonly bool _exists;

        public FakeChecker(string key, bool exists = false)
        {
            HandledKeys = [key];
            _exists = exists;
        }

        public IReadOnlyList<string> HandledKeys { get; }
        public int Calls { get; private set; }

        public Task<bool> ExistsAsync(
            string entityTypeKey,
            Guid entityId,
            Guid? tenantId,
            CancellationToken ct
        )
        {
            Calls++;
            return Task.FromResult(_exists);
        }

        public Task<IReadOnlySet<Guid>> ExistsBatchAsync(
            string entityTypeKey,
            IReadOnlyCollection<Guid> entityIds,
            Guid? tenantId,
            CancellationToken ct
        )
        {
            Calls++;
            return Task.FromResult<IReadOnlySet<Guid>>(
                _exists ? entityIds.ToHashSet() : new HashSet<Guid>()
            );
        }
    }
}
