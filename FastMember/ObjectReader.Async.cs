#if NET
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;

namespace FastMember
{
    public partial class ObjectReader
    {
        /// <summary>
        /// Creates a new ObjectReader instance for reading the supplied asynchronous data. The reader
        /// must be read with ReadAsync, not Read.
        /// </summary>
        /// <param name="source">The sequence of objects to represent</param>
        /// <param name="members">The members that should be exposed to the reader</param>
        public static ObjectReader CreateAsync<[DynamicallyAccessedMembers(TypeHelpers.AccessedMembers)] T>(IAsyncEnumerable<T> source, params string[]? members)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return new AsyncObjectReader<T>(source, members);
        }

        private sealed class AsyncObjectReader<[DynamicallyAccessedMembers(TypeHelpers.AccessedMembers)] T> : ObjectReader
        {
            // The source only accepts a token when enumeration starts, but ReadAsync is given one each time.
            private readonly CancellationTokenSource cancel = new CancellationTokenSource();
            private IAsyncEnumerator<T>? asyncSource;

            internal AsyncObjectReader(IAsyncEnumerable<T> source, string[]? members) : base(members, typeof(T))
            {
                asyncSource = source.GetAsyncEnumerator(cancel.Token);
            }

            public override bool IsClosed => asyncSource == null;

            public override bool Read()
                => throw new NotSupportedException("This reader has an asynchronous source, so it must be read with ReadAsync");

            public override async Task<bool> ReadAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var tmp = asyncSource;
                if (active && tmp != null)
                {
                    bool haveValue;
                    try
                    {
                        using (cancellationToken.UnsafeRegister(static state => ((CancellationTokenSource)state!).Cancel(), cancel))
                        {
                            haveValue = await tmp.MoveNextAsync().ConfigureAwait(false);
                        }
                    }
                    catch (OperationCanceledException ex) when (cancellationToken.IsCancellationRequested)
                    {
                        // report the caller's token, not ours
                        throw new OperationCanceledException(ex.Message, ex, cancellationToken);
                    }
                    if (haveValue)
                    {
                        current = tmp.Current;
                        return true;
                    }
                }
                active = false;
                current = null;
                return false;
            }

            public override async Task CloseAsync()
            {
                active = false;
                current = null;
                var tmp = asyncSource;
                asyncSource = null;
                if (tmp != null)
                {
                    await tmp.DisposeAsync().ConfigureAwait(false);
                    cancel.Dispose();
                }
            }

            public override async ValueTask DisposeAsync()
            {
                await CloseAsync().ConfigureAwait(false);
                await base.DisposeAsync().ConfigureAwait(false);
            }

            private protected override void Shutdown()
            {
                // this has to block, but using another thread means that the source can't deadlock by needing this one
                if (asyncSource != null) Task.Run(CloseAsync).GetAwaiter().GetResult();
            }
        }
    }
}
#endif
