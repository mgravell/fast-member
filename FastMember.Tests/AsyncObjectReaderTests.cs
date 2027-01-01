#if NET
using System;
using System.Collections.Generic;
using System.Data;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using FastMember;
using Xunit;

namespace FastMemberTests
{
    public class AsyncObjectReaderTests
    {
        public class Row
        {
            public int Id { get; set; }
            public string Name { get; set; }
        }

        private int disposeCount;

        private async IAsyncEnumerable<Row> GetRows(int count, bool yield = true, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            try
            {
                for (int i = 0; i < count; i++)
                {
                    if (yield) await Task.Yield();
                    yield return new Row { Id = i, Name = i == 1 ? null : "n" + i };
                }
                if (count < 0) await Task.Delay(Timeout.Infinite, cancellationToken);
            }
            finally
            {
                if (yield) await Task.Yield();
                disposeCount++;
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task ReadsAllRows(bool yield)
        {
            var token = TestContext.Current.CancellationToken;
            await using (var reader = ObjectReader.CreateAsync(GetRows(3, yield, token), "Name", "Id"))
            {
                Assert.Equal(2, reader.FieldCount);
                for (int i = 0; i < 3; i++)
                {
                    Assert.True(await reader.ReadAsync(token));
                    Assert.Equal(i == 1 ? DBNull.Value : "n" + i, reader.GetValue(0));
                    Assert.Equal(i, reader.GetInt32(1));
                }
                Assert.False(await reader.ReadAsync(token));
                Assert.False(await reader.ReadAsync(token));
                Assert.False(reader.IsClosed);
            }
            Assert.Equal(1, disposeCount);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task DisposesSourceOnce(bool async)
        {
            var reader = ObjectReader.CreateAsync(GetRows(3, cancellationToken: TestContext.Current.CancellationToken));
            Assert.True(await reader.ReadAsync(TestContext.Current.CancellationToken));
            for (int i = 0; i < 2; i++)
            {
                if (async) await reader.DisposeAsync();
                else reader.Dispose();
            }
            Assert.True(reader.IsClosed);
            Assert.Equal(1, disposeCount);
            Assert.False(await reader.ReadAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task ReadAsyncTokenCancelsSource()
        {
            await using var reader = ObjectReader.CreateAsync(GetRows(-1, cancellationToken: TestContext.Current.CancellationToken));
            using var cancel = new CancellationTokenSource();
            var pending = reader.ReadAsync(cancel.Token);
            Assert.False(pending.IsCompleted);

            cancel.Cancel();
            var ex = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
            Assert.Equal(cancel.Token, ex.CancellationToken);
            Assert.Equal(1, disposeCount);
        }

        [Fact]
        public void SynchronousReadIsNotSupported()
        {
            using var reader = ObjectReader.CreateAsync(GetRows(3, cancellationToken: TestContext.Current.CancellationToken));
            Assert.Contains("ReadAsync", Assert.Throws<NotSupportedException>(() => reader.Read()).Message);
            Assert.Throws<NotSupportedException>(() => new DataTable().Load(reader));
        }

        [Fact]
        public void NullSource() => Assert.Throws<ArgumentNullException>(() => ObjectReader.CreateAsync<Row>(null));
    }
}
#endif
