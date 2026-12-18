/*
 File: backend/tests/Nabz.V2.Tests/CommandExecutionTests.cs
 Description: Idempotent receipt behavior and command ID conflict rejection
 Parent Dependencies: Nabz.Application, Nabz.Infrastructure
*/
using Nabz.Application.V2;
using Nabz.Domain.V2;
using Nabz.Infrastructure.V2;
using Xunit;

namespace Nabz.V2.Tests;

public sealed class CommandExecutionTests
{
    [Fact]
    public async Task SameCommandReplaysResultInsteadOfRepeatingMutation()
    {
        var receipts = new ReceiptStore();
        var service = new CommandExecution(receipts, receipts);
        var actor = new Actor(3, 5, new HashSet<Role> { Role.Clinician });
        var id = Guid.NewGuid();
        var calls = 0;
        var first = await service.RunAsync(actor, id, "test", new { Value = 17 }, _ => Task.FromResult(++calls), default);
        var next = await service.RunAsync(actor, id, "test", new { Value = 17 }, _ => Task.FromResult(++calls), default);
        Assert.False(first.IsReplay);
        Assert.True(next.IsReplay);
        Assert.Equal(first.Value, next.Value);
        Assert.Equal(1, calls);
        Assert.Single(receipts.Receipts);
        await Assert.ThrowsAsync<ConflictException>(() => service.RunAsync(actor, id, "test", new { Value = 18 }, _ => Task.FromResult(++calls), default));
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task EmptyCommandIdRejectedBeforeExecutingMutation()
    {
        var receipts = new ReceiptStore();
        var service = new CommandExecution(receipts, receipts);
        var actor = new Actor(3, 5, new HashSet<Role>());
        var calls = 0;
        await Assert.ThrowsAsync<DomainRuleException>(() => service.RunAsync(actor, Guid.Empty, "test", new { Value = 17 }, _ => Task.FromResult(++calls), default));
        Assert.Equal(0, calls);
        Assert.Empty(receipts.Receipts);
    }

    private sealed class ReceiptStore : ICommandRepository, IV2UnitOfWork
    {
        public List<CommandReceipt> Receipts { get; } = [];
        public Task<CommandReceipt?> FindReceiptAsync(long actorId, Guid commandId, CancellationToken ct) =>
            Task.FromResult(Receipts.SingleOrDefault(x => x.ActorAccountId == actorId && x.CommandId == commandId));
        public void AddReceipt(CommandReceipt receipt) => Receipts.Add(receipt);
        public void AddAudit(AuditEvent audit) { }
        public void AddOutbox(OutboxMessage message) { }
        public Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct) => action(ct);
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
