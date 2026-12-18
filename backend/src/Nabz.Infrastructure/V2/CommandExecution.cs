/*
 File: backend/src/Nabz.Infrastructure/V2/CommandExecution.cs
 Description: Durable idempotency, audit and outbox orchestration
 Parent Dependencies: Nabz.Infrastructure, Nabz.Application
 */
using System.Security.Cryptography;
using System.Text.Json;
using Nabz.Application.V2;
using Nabz.Domain.V2;

namespace Nabz.Infrastructure.V2;

public sealed class CommandExecution(ICommandRepository commands, IV2UnitOfWork uow)
{
    public Task<CommandResult<T>> RunAsync<T>(Actor actor, Guid requestId, string operation, object request,
        Func<CancellationToken, Task<T>> action, CancellationToken ct) => uow.ExecuteAsync(async token =>
    {
        if (requestId == Guid.Empty) throw new DomainRuleException("command_id_required");
        var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request)));
        var receipt = await commands.FindReceiptAsync(actor.AccountId, requestId, token);
        if (receipt is not null)
        {
            if (receipt.Operation != operation || receipt.RequestHash != hash) throw new ConflictException("command_id_reused");
            return new CommandResult<T>(JsonSerializer.Deserialize<T>(receipt.ResultJson)!, true);
        }
        var result = await action(token);
        // رسید در همان تراکنش داده و Outbox ذخیره می‌شود تا retry نتیجه را تکثیر نکند.
        commands.AddReceipt(new() { CommandId = requestId, ActorAccountId = actor.AccountId, Operation = operation, RequestHash = hash, ResultJson = JsonSerializer.Serialize(result) });
        await uow.SaveAsync(token);
        return new(result, false);
    }, ct);
}
