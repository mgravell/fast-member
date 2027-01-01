using System;
using System.Collections.Generic;
using FastMember;

namespace Compat
{
    public static class UnsignedConsumer
    {
        public static object GetAccessor(Type type) => TypeAccessor.Create(type);

        public static object Read(object obj, string name) => ObjectAccessor.Create(obj)[name];

        public static int CountColumns<T>(IEnumerable<T> source)
        {
            using (var reader = ObjectReader.Create(source)) return reader.FieldCount;
        }
    }
}
