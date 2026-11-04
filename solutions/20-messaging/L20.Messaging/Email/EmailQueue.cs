using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace L20.Messaging.Email;

public sealed record EmailJob(string To, string Subject, string Body);

public interface IEmailSender
{
    Task SendAsync(EmailJob job, CancellationToken ct);
}

public sealed class ConsoleEmailSender(ILogger<ConsoleEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailJob job, CancellationToken ct)
    {
        logger.LogInformation("EMAIL to {To}: {Subject}", job.To, job.Subject);
        return Task.CompletedTask;
    }
}

// Exercise 2: an in-memory queue. Fast and simple, but jobs still in the queue are LOST
// if the process stops. Use it only for work you can afford to lose; see README for Hangfire.
public sealed class EmailQueue
{
    private readonly Channel<EmailJob> _channel = Channel.CreateBounded<EmailJob>(
        new BoundedChannelOptions(1_000) { FullMode = BoundedChannelFullMode.Wait });

    public ValueTask EnqueueAsync(EmailJob job, CancellationToken ct = default) => _channel.Writer.WriteAsync(job, ct);
    public IAsyncEnumerable<EmailJob> DequeueAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
    public int Pending => _channel.Reader.Count;
}

public sealed class EmailWorker(EmailQueue queue, IEmailSender sender, ILogger<EmailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in queue.DequeueAllAsync(stoppingToken))
        {
            try
            {
                await sender.SendAsync(job, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Failed to send email to {To}", job.To);
            }
        }
    }
}
