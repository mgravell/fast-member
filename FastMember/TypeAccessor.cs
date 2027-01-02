using System;
using System.Collections;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Dynamic;
using System.Linq;

namespace FastMember
{
    /// <summary>
    /// Provides by-name member-access to objects of a given type
    /// </summary>
    public abstract class TypeAccessor
    {
        // hash-table has better read-without-locking semantics than dictionary
        private static readonly Hashtable publicAccessorsOnly = new Hashtable(), nonPublicAccessors = new Hashtable();
        private static readonly Hashtable publicIgnoreCaseAccessors = new Hashtable(), nonPublicIgnoreCaseAccessors = new Hashtable();
        private static readonly object accessorLock = new object();

        /// <summary>
        /// Does this type support new instances via a parameterless constructor?
        /// </summary>
        public virtual bool CreateNewSupported { get { return false; } }
        /// <summary>
        /// Create a new instance of this type
        /// </summary>
        public virtual object CreateNew() { throw new NotSupportedException(); }

        /// <summary>
        /// Can this type be queried for member availability?
        /// </summary>
        public virtual bool GetMembersSupported { get { return false; } }
        /// <summary>
        /// Query the members available for this type
        /// </summary>
        public virtual MemberSet GetMembers() { throw new NotSupportedException(); }

        /// <summary>
        /// Provides a type-specific accessor, allowing by-name access for all objects of that type
        /// </summary>
        /// <remarks>The accessor is cached internally; a pre-existing accessor may be returned</remarks>
        public static TypeAccessor Create([DynamicallyAccessedMembers(TypeHelpers.AccessedMembers)] Type type)
        {
            return CreateCore(type, false, false);
        }

        /// <summary>
        /// Provides a type-specific accessor, allowing by-name access for all objects of that type
        /// </summary>
        /// <typeparam name="T">The type to access</typeparam>
        /// <remarks>This is the same accessor as from <see cref="Create(Type)"/>, but is faster to find when it already exists</remarks>
        public static TypeAccessor Create<[DynamicallyAccessedMembers(TypeHelpers.AccessedMembers)] T>()
            => Cache<T>.Instance ?? (Cache<T>.Instance = CreateCore(typeof(T), false, false));

        // not a static initializer, because then any exception would be wrapped, and permanent
        private static class Cache<T>
        {
            public static TypeAccessor? Instance;
        }

        /// <summary>
        /// Provides a type-specific accessor, allowing by-name access for all objects of that type
        /// </summary>
        /// <param name="type">The type to access</param>
        /// <param name="allowNonPublicAccessors">Whether to include non-public fields and properties, and the non-public accessors of public properties</param>
        /// <remarks>The accessor is cached internally; a pre-existing accessor may be returned</remarks>
        [RequiresUnreferencedCode(TypeHelpers.TrimmingMessage)]
        public static TypeAccessor Create([DynamicallyAccessedMembers(TypeHelpers.AccessedMembers)] Type type, bool allowNonPublicAccessors)
        {
            return CreateCore(type, allowNonPublicAccessors, false);
        }

        /// <summary>
        /// Creates or retrieves an accessor for the specified type.
        /// </summary>
        /// <param name="type">The type to access.</param>
        /// <param name="allowNonPublicAccessors">Whether to include non-public fields and properties, and the non-public accessors of public properties</param>
        /// <param name="ignoreCase">Whether to fall back from an exact match to an ordinal case-insensitive match.</param>
        /// <exception cref="NotSupportedException">Case-insensitive lookup was requested for a dynamic type other than <see cref="ExpandoObject"/>.</exception>
        /// <remarks>An ambiguous fallback lookup throws <see cref="AmbiguousMatchException"/> when reading or writing.</remarks>
        [RequiresUnreferencedCode(TypeHelpers.TrimmingMessage)]
        public static TypeAccessor Create([DynamicallyAccessedMembers(TypeHelpers.AccessedMembers)] Type type, bool allowNonPublicAccessors, bool ignoreCase)
        {
            return CreateCore(type, allowNonPublicAccessors, ignoreCase);
        }

        private static TypeAccessor CreateCore([DynamicallyAccessedMembers(TypeHelpers.AccessedMembers)] Type type, bool allowNonPublicAccessors, bool ignoreCase)
        {
            if (type == null) throw new ArgumentNullException("type");
            var lookup = allowNonPublicAccessors ? nonPublicAccessors : publicAccessorsOnly;
            if (ignoreCase)
                lookup = allowNonPublicAccessors ? nonPublicIgnoreCaseAccessors : publicIgnoreCaseAccessors;
            TypeAccessor? obj = (TypeAccessor?)lookup[type];
            if (obj != null) return obj;

            lock (accessorLock)
            {
                // double-check
                obj = (TypeAccessor?)lookup[type];
                if (obj != null) return obj;

                // generated accessors only have the public members
                obj = ignoreCase ? CreateIgnoreCase(type, allowNonPublicAccessors) : (allowNonPublicAccessors ? null : GeneratedTypeAccessor.TryCreate(type)) ?? CreateNew(type, allowNonPublicAccessors);

                lookup[type] = obj;
                return obj;
            }
        }

        // this only changes how names are found, so it wraps the usual accessor, whether that is generated or not
        private static TypeAccessor CreateIgnoreCase([DynamicallyAccessedMembers(TypeHelpers.AccessedMembers)] Type type, bool allowNonPublicAccessors)
        {
            if (type == typeof(ExpandoObject)) return ExpandoIgnoreCaseAccessor.Singleton;
            if (typeof(IDynamicMetaObjectProvider).IsAssignableFrom(type))
                throw new NotSupportedException("Case-insensitive lookup of dynamic members is supported only for ExpandoObject.");
            return new IgnoreCaseAccessor(CreateCore(type, allowNonPublicAccessors, false));
        }

        /// <summary>
        /// Get the value of a named member on the target instance, if there is a member with that name that can be read
        /// </summary>
        /// <returns>Whether the value was read; this is false only because of the name, so other problems, such as a target of the wrong type, are exceptions as usual</returns>
        /// <exception cref="NotSupportedException">The target is a dynamic object other than <see cref="ExpandoObject"/>.</exception>
        public virtual bool TryGet(object target, string name, out object? value)
        {
            if (name == null) throw new ArgumentNullException(nameof(name));
            bool result = CanAccess(name, false);
            value = result ? this[target, name] : null;
            return result;
        }

        /// <summary>
        /// Set the value of a named member on the target instance, if there is a member with that name that can be written
        /// </summary>
        /// <returns>Whether the value was written; this is false only because of the name, so other problems, such as a value of the wrong type, are exceptions as usual</returns>
        /// <exception cref="NotSupportedException">The target is a dynamic object other than <see cref="ExpandoObject"/>.</exception>
        public virtual bool TrySet(object target, string name, object? value)
        {
            if (name == null) throw new ArgumentNullException(nameof(name));
            if (!CanAccess(name, true)) return false;
            this[target, name] = value;
            return true;
        }

        /// <summary>
        /// Whether the named member exists, and this accessor can read or write it
        /// </summary>
        /// <param name="name">The name of the member</param>
        /// <param name="isWrite">Whether the member is to be written, rather than read</param>
        protected virtual bool CanAccess(string name, bool isWrite)
            => GetMembers().Any(x => x.Name == name && !x.IsIndexer && (isWrite ? x.CanWrite : x.CanRead));

        sealed class IgnoreCaseAccessor : TypeAccessor
        {
            private readonly TypeAccessor accessor;
            private readonly HashSet<string> exactNames;
            // null if ambiguous
            private readonly Dictionary<string, string?> fallbackNames =
                new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

            public IgnoreCaseAccessor(TypeAccessor accessor)
            {
                this.accessor = accessor;
                // a name can be repeated, if a derived type hides a member
                exactNames = new HashSet<string>(accessor.GetMembers().Where(x => !x.IsIndexer).Select(x => x.Name));
                foreach (var name in exactNames)
                    fallbackNames[name] = fallbackNames.ContainsKey(name) ? null : name;
            }

            public override bool CreateNewSupported => accessor.CreateNewSupported;
            public override object CreateNew() => accessor.CreateNew();
            public override bool GetMembersSupported => accessor.GetMembersSupported;
            public override MemberSet GetMembers() => accessor.GetMembers();
            protected override bool CanAccess(string name, bool isWrite) => accessor.CanAccess(ResolveName(name), isWrite);

            public override object? this[object target, string name]
            {
                get { return accessor[target, ResolveName(name)]; }
                set { accessor[target, ResolveName(name)] = value; }
            }

            private string ResolveName(string name)
            {
                if (name == null || exactNames.Contains(name) || !fallbackNames.TryGetValue(name, out var match))
                    return name!; // including if missing, so that the usual exception is thrown
                return match ?? throw AmbiguousName(name);
            }
        }

        sealed class ExpandoIgnoreCaseAccessor : TypeAccessor
        {
            public static readonly ExpandoIgnoreCaseAccessor Singleton = new ExpandoIgnoreCaseAccessor();

            public override object? this[object target, string name]
            {
                get { return CallSiteCache.GetValue(ResolveName(target, name), target); }
                set { CallSiteCache.SetValue(ResolveName(target, name), target, value); }
            }
            public override bool TryGet(object target, string name, out object? value) => CallSiteCache.TryGetValue(ResolveName(target, name), target, out value);
            public override bool TrySet(object target, string name, object? value) => CallSiteCache.TrySetValue(ResolveName(target, name), target, value);

            private static string ResolveName(object target, string name)
            {
                var members = (IDictionary<string, object?>)(ExpandoObject)target;
                if (members.ContainsKey(name)) return name;

                string? match = null;
                foreach (var candidate in members.Keys)
                {
                    if (!StringComparer.OrdinalIgnoreCase.Equals(candidate, name)) continue;
                    if (match != null) throw AmbiguousName(name);
                    match = candidate;
                }
                return match ?? name;
            }
        }

        private static AmbiguousMatchException AmbiguousName(string name)
            => new AmbiguousMatchException($"Multiple members match '{name}' when ignoring case.");

        sealed class DynamicAccessor : TypeAccessor
        {
            public static readonly DynamicAccessor Singleton = new DynamicAccessor();
            private DynamicAccessor() { }
            public override object? this[object target, string name]
            {
                get { return CallSiteCache.GetValue(name, target); }
                set { CallSiteCache.SetValue(name, target, value); }
            }
            public override bool TryGet(object target, string name, out object? value) => CallSiteCache.TryGetValue(name, target, out value);
            public override bool TrySet(object target, string name, object? value) => CallSiteCache.TrySetValue(name, target, value);
        }

        private static AssemblyBuilder? assembly;
        private static ModuleBuilder? module;
        private static int counter;

        private static int GetNextCounterValue()
        {
            return Interlocked.Increment(ref counter);
        }

        static readonly MethodInfo tryGetValue = typeof(Dictionary<string, int>).GetMethod("TryGetValue")!;
        [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "The backing field is only for non-public access, which has RequiresUnreferencedCode")]
        private static void WriteMapImpl(ILGenerator il, Type type, List<MemberInfo> members, FieldBuilder? mapField, bool allowNonPublicAccessors, bool isGet, HashSet<string> accessible)
        {
            OpCode obj, index, value;

            Label fail = il.DefineLabel();
            if (mapField == null)
            {
                index = OpCodes.Ldarg_0;
                obj = OpCodes.Ldarg_1;
                value = OpCodes.Ldarg_2;
            }
            else
            {
                il.DeclareLocal(typeof(int));
                index = OpCodes.Ldloc_0;
                obj = OpCodes.Ldarg_1;
                value = OpCodes.Ldarg_3;

                il.Emit(OpCodes.Ldarg_0);
                il.Emit(OpCodes.Ldfld, mapField);
                il.Emit(OpCodes.Ldarg_2);
                il.Emit(OpCodes.Ldloca_S, (byte)0);
                il.EmitCall(OpCodes.Callvirt, tryGetValue, null);
                il.Emit(OpCodes.Brfalse, fail);
            }
            Label[] labels = new Label[members.Count];
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i] = il.DefineLabel();
            }
            il.Emit(index);
            il.Emit(OpCodes.Switch, labels);
            il.MarkLabel(fail);
            il.Emit(OpCodes.Ldstr, "name");
            il.Emit(mapField == null ? OpCodes.Ldnull : OpCodes.Ldarg_2); // without a map, DelegateAccessor has already checked the name
            il.Emit(OpCodes.Ldstr, GetNotFoundMessage(type));
            il.Emit(OpCodes.Newobj, outOfRangeCtor);
            il.Emit(OpCodes.Throw);
            for (int i = 0; i < labels.Length; i++)
            {
                il.MarkLabel(labels[i]);
                var member = members[i];
                bool isFail = true;

                void WriteField(FieldInfo fieldToWrite)
                {
                    if (!fieldToWrite.FieldType.IsByRef)
                    {
                        il.Emit(obj);
                        Cast(il, type, true);
                        if (isGet)
                        {
                            il.Emit(OpCodes.Ldfld, fieldToWrite);
                            if (fieldToWrite.FieldType.IsValueType) il.Emit(OpCodes.Box, fieldToWrite.FieldType);
                        }
                        else
                        {
                            il.Emit(value);
                            Cast(il, fieldToWrite.FieldType, false);
                            il.Emit(OpCodes.Stfld, fieldToWrite);
                        }
                        il.Emit(OpCodes.Ret);
                        isFail = false;
                    }
                }
                if (member is FieldInfo field)
                {
                    WriteField(field);
                }
                else if (member is PropertyInfo prop)
                {
                    var propType = prop.PropertyType;
                    bool isByRef = propType.IsByRef, isValid = true;
                    if (isByRef)
                    {
                        if (!isGet && prop.CustomAttributes.Any(x => x.AttributeType.FullName == "System.Runtime.CompilerServices.IsReadOnlyAttribute"))
                        {
                            isValid = false; // can't assign indirectly to ref-readonly
                        }
                        propType = propType.GetElementType()!; // from "ref Foo" to "Foo"
                    }

                    var accessor = (isGet | isByRef) ? prop.GetGetMethod(allowNonPublicAccessors) : prop.GetSetMethod(allowNonPublicAccessors);
                    if (accessor == null && allowNonPublicAccessors && !isByRef)
                    {
                        // No getter/setter, use backing field instead if it exists
                        var backingField = $"<{prop.Name}>k__BackingField";
                        var backing = prop.DeclaringType?.GetField(backingField, BindingFlags.Instance | BindingFlags.NonPublic);

                        if (backing != null)
                        {
                            WriteField(backing);
                        }
                    }
                    else if (isValid && accessor != null)
                    {
                        il.Emit(obj);
                        Cast(il, type, true); // cast the input object to the right target type

                        if (isGet)
                        {
                            il.EmitCall(type.IsValueType ? OpCodes.Call : OpCodes.Callvirt, accessor, null);
                            if (isByRef) il.Emit(OpCodes.Ldobj, propType); // defererence if needed
                            if (propType.IsValueType) il.Emit(OpCodes.Box, propType); // box the value if needed
                        }
                        else
                        {
                            // when by-ref, we get the target managed pointer *first*, i.e. put obj.TheRef on the stack
                            if (isByRef) il.EmitCall(type.IsValueType ? OpCodes.Call : OpCodes.Callvirt, accessor, null);

                            // load the new value, and type it
                            il.Emit(value);
                            Cast(il, propType, false);

                            if (isByRef)
                            {   // assign to the managed pointer
                                il.Emit(OpCodes.Stobj, propType);
                            }
                            else
                            {   // call the setter
                                il.EmitCall(type.IsValueType ? OpCodes.Call : OpCodes.Callvirt, accessor, null);
                            }
                        }
                        il.Emit(OpCodes.Ret);
                        isFail = false;
                    }
                }
                if (!isFail) accessible.Add(member.Name);
                else
                {
                    il.Emit(OpCodes.Ldstr, "name");
                    il.Emit(OpCodes.Ldstr, member.Name);
                    il.Emit(OpCodes.Ldstr, GetCannotAccessMessage(type, isGet));
                    il.Emit(OpCodes.Newobj, outOfRangeCtor);
                    il.Emit(OpCodes.Throw);
                }
            }
        }

        private static readonly ConstructorInfo outOfRangeCtor = typeof(ArgumentOutOfRangeException).GetConstructor(new Type[] { typeof(string), typeof(object), typeof(string) })!;
        internal static string GetNotFoundMessage(Type type) => $"The member was not found on type '{type}'.";
        internal static string GetCannotAccessMessage(Type type, bool isGet) => $"The member cannot be {(isGet ? "read" : "written")} on type '{type}'.";

        /// <summary>
        /// A TypeAccessor based on a Type implementation, with available member metadata
        /// </summary>
        protected abstract class RuntimeTypeAccessor : TypeAccessor
        {
            /// <summary>
            /// Returns the Type represented by this accessor
            /// </summary>
            [DynamicallyAccessedMembers(TypeHelpers.AccessedMembers)]
            protected abstract Type Type { get; }

            /// <summary>
            /// Can this type be queried for member availability?
            /// </summary>
            public override bool GetMembersSupported { get { return true; } }
            private MemberSet? members;
            /// <summary>
            /// Query the members available for this type
            /// </summary>
            public override MemberSet GetMembers()
            {
                return members ?? (members = new MemberSet(Type, AllowNonPublicAccessors));
            }
            internal virtual bool AllowNonPublicAccessors => false;

            // the names that can be used; these are only missing if this was not created by us
            private HashSet<string>? readable, writable;
            internal void SetAccessible(HashSet<string> readable, HashSet<string> writable)
            {
                this.readable = readable;
                this.writable = writable;
            }
            /// <summary>
            /// Whether the named member exists, and this accessor can read or write it
            /// </summary>
            protected override bool CanAccess(string name, bool isWrite) => (isWrite ? writable : readable)?.Contains(name) ?? base.CanAccess(name, isWrite);
        }
        sealed class DelegateAccessor : RuntimeTypeAccessor
        {
            private readonly Dictionary<string, int> map;
            private readonly Func<int, object, object?> getter;
            private readonly Action<int, object, object?> setter;
            private readonly Func<object>? ctor;
            [DynamicallyAccessedMembers(TypeHelpers.AccessedMembers)]
            private readonly Type type;
            private readonly bool allowNonPublicAccessors;
            [DynamicallyAccessedMembers(TypeHelpers.AccessedMembers)]
            protected override Type Type
            {
                get { return type; }
            }
            internal override bool AllowNonPublicAccessors => allowNonPublicAccessors;
            public DelegateAccessor(Dictionary<string, int> map, Func<int, object, object?> getter, Action<int, object, object?> setter, Func<object>? ctor, [DynamicallyAccessedMembers(TypeHelpers.AccessedMembers)] Type type, bool allowNonPublicAccessors)
            {
                this.map = map;
                this.getter = getter;
                this.setter = setter;
                this.ctor = ctor;
                this.type = type;
                this.allowNonPublicAccessors = allowNonPublicAccessors;
            }
            public override bool CreateNewSupported { get { return ctor != null; } }
            public override object CreateNew()
            {
                return ctor != null ? ctor() : base.CreateNew();
            }
            public override object? this[object target, string name]
            {
                get
                {
                    int index;
                    if (map.TryGetValue(name, out index)) return getter(index, target);
                    else throw new ArgumentOutOfRangeException(nameof(name), name, GetNotFoundMessage(type));
                }
                set
                {
                    int index;
                    if (map.TryGetValue(name, out index)) setter(index, target, value);
                    else throw new ArgumentOutOfRangeException(nameof(name), name, GetNotFoundMessage(type));
                }
            }
        }

        private static bool IsFullyPublic(Type type, PropertyInfo[] props, bool allowNonPublicAccessors)
        {
            if (!type.IsVisible) return false;
            if (IsCollectible(type)) return false; // our assembly isn't collectible, so can't refer to it

            if (allowNonPublicAccessors)
            {
                for (int i = 0; i < props.Length; i++)
                {
                    // either non-public, or missing, in which case we might use the (private) backing field
                    if (props[i].GetGetMethod(false) == null || props[i].GetSetMethod(false) == null) return false;
                }
            }

            return true;
        }

        private static bool IsCollectible(Type type)
        {
#if NET
            return type.IsCollectible;
#else
            // can't ask, but a dynamic assembly might be
            return type.Assembly.IsDynamic || (type.IsGenericType && type.GetGenericArguments().Any(IsCollectible));
#endif
        }
        [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "This checks IsDynamicCodeSupported, but the analyzer only understands that from .NET 9")]
        static TypeAccessor CreateNew([DynamicallyAccessedMembers(TypeHelpers.AccessedMembers)] Type type, bool allowNonPublicAccessors)
        {
            if (typeof(IDynamicMetaObjectProvider).IsAssignableFrom(type))
            {
                return DynamicAccessor.Singleton;
            }
            if (RuntimeFeature.IsDynamicCodeSupported) return Emit(type, allowNonPublicAccessors);

            throw new PlatformNotSupportedException(allowNonPublicAccessors
                ? $"Non-public access to type '{type}' is not supported, because code can't be created at runtime on this platform."
                : $"Type '{type}' has no generated accessor, and one can't be created at runtime on this platform. Add [GenerateAccessor] to the type.");
        }

        [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The new type derives from RuntimeTypeAccessor, but does not use these")]
        [UnconditionalSuppressMessage("Trimming", "IL2110", Justification = "The new type derives from RuntimeTypeAccessor, but does not use these")]
        [UnconditionalSuppressMessage("Trimming", "IL2111", Justification = "The new type derives from RuntimeTypeAccessor, but does not use these")]
        [RequiresDynamicCode("Creates code at runtime")]
        private static TypeAccessor Emit([DynamicallyAccessedMembers(TypeHelpers.AccessedMembers)] Type type, bool allowNonPublicAccessors)
        {
            PropertyInfo[] props = type.GetTypeAndInterfaceProperties(BindingFlags.Public | BindingFlags.Instance);
            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
            Dictionary<string, int> map = new Dictionary<string, int>();
            List<MemberInfo> members = new List<MemberInfo>(props.Length + fields.Length);
            int i = 0;
            foreach (var prop in props)
            {
                if (!map.ContainsKey(prop.Name) && prop.GetIndexParameters().Length == 0)
                {
                    map.Add(prop.Name, i++);
                    members.Add(prop);
                }
            }
            foreach (var field in fields) if (!map.ContainsKey(field.Name)) { map.Add(field.Name, i++); members.Add(field); }

            bool hasNonPublicMembers = false;
            if (allowNonPublicAccessors)
            {
                // these are last so that a public member always wins
                foreach (var member in type.GetNonPublicMembers())
                {
                    if (!map.ContainsKey(member.Name))
                    {
                        map.Add(member.Name, i++);
                        members.Add(member);
                        hasNonPublicMembers = true;
                    }
                }
            }

            ConstructorInfo? ctor = null;
            if (type.IsClass && !type.IsAbstract)
            {
                ctor = type.GetConstructor(Type.EmptyTypes);
            }
            ILGenerator il;
            HashSet<string> readable = new HashSet<string>(), writable = new HashSet<string>();
            if (hasNonPublicMembers || !IsFullyPublic(type, props, allowNonPublicAccessors))
            {
                // an interface cannot own a DynamicMethod
                DynamicMethod NewMethod(string suffix, Type? returnType, Type[] args) => type.IsInterface
                    ? new DynamicMethod(type.FullName + suffix, returnType, args, type.Module, true)
                    : new DynamicMethod(type.FullName + suffix, returnType, args, type, true);
                DynamicMethod dynGetter = NewMethod("_get", typeof(object), new Type[] { typeof(int), typeof(object) }),
                              dynSetter = NewMethod("_set", null, new Type[] { typeof(int), typeof(object), typeof(object) });
                WriteMapImpl(dynGetter.GetILGenerator(), type, members, null, allowNonPublicAccessors, true, readable);
                WriteMapImpl(dynSetter.GetILGenerator(), type, members, null, allowNonPublicAccessors, false, writable);
                DynamicMethod? dynCtor = null;
                if (ctor != null)
                {
                    dynCtor = new DynamicMethod(type.FullName + "_ctor", typeof(object), Type.EmptyTypes, type, true);
                    il = dynCtor.GetILGenerator();
                    il.Emit(OpCodes.Newobj, ctor);
                    il.Emit(OpCodes.Ret);
                }
                var delegateAccessor = new DelegateAccessor(
                    map,
                    (Func<int, object, object?>)dynGetter.CreateDelegate(typeof(Func<int, object, object>)),
                    (Action<int, object, object?>)dynSetter.CreateDelegate(typeof(Action<int, object, object>)),
                    dynCtor == null ? null : (Func<object>)dynCtor.CreateDelegate(typeof(Func<object>)), type, allowNonPublicAccessors);
                delegateAccessor.SetAccessible(readable, writable);
                return delegateAccessor;
            }

            // note this region is synchronized; only one is being created at a time so we don't need to stress about the builders
            if (assembly == null)
            {
                const string Name = "FastMember_dynamic";
                assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName(Name), AssemblyBuilderAccess.Run);
                module = assembly.DefineDynamicModule(Name);
            }
            TypeAttributes attribs = typeof(TypeAccessor).Attributes;
            TypeBuilder tb = module!.DefineType("FastMember_dynamic." + type.Name + "_" + GetNextCounterValue(),
                (attribs | TypeAttributes.Sealed | TypeAttributes.Public) & ~(TypeAttributes.Abstract | TypeAttributes.NotPublic), typeof(RuntimeTypeAccessor));

            il = tb.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, new[] {
                typeof(Dictionary<string,int>)
            }).GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            FieldBuilder mapField = tb.DefineField("_map", typeof(Dictionary<string, int>), FieldAttributes.InitOnly | FieldAttributes.Private);
            il.Emit(OpCodes.Stfld, mapField);
            il.Emit(OpCodes.Ret);


            PropertyInfo indexer = typeof(TypeAccessor).GetProperty("Item")!;
            MethodInfo baseGetter = indexer.GetGetMethod()!, baseSetter = indexer.GetSetMethod()!;
            MethodBuilder body = tb.DefineMethod(baseGetter.Name, baseGetter.Attributes & ~MethodAttributes.Abstract, typeof(object), new Type[] { typeof(object), typeof(string) });
            il = body.GetILGenerator();
            WriteMapImpl(il, type, members, mapField, allowNonPublicAccessors, true, readable);
            tb.DefineMethodOverride(body, baseGetter);

            body = tb.DefineMethod(baseSetter.Name, baseSetter.Attributes & ~MethodAttributes.Abstract, null, new Type[] { typeof(object), typeof(string), typeof(object) });
            il = body.GetILGenerator();
            WriteMapImpl(il, type, members, mapField, allowNonPublicAccessors, false, writable);
            tb.DefineMethodOverride(body, baseSetter);

            MethodInfo baseMethod;
            if (ctor != null)
            {
                baseMethod = typeof(TypeAccessor).GetProperty("CreateNewSupported")!.GetGetMethod()!;
                body = tb.DefineMethod(baseMethod.Name, baseMethod.Attributes, baseMethod.ReturnType, Type.EmptyTypes);
                il = body.GetILGenerator();
                il.Emit(OpCodes.Ldc_I4_1);
                il.Emit(OpCodes.Ret);
                tb.DefineMethodOverride(body, baseMethod);

                baseMethod = typeof(TypeAccessor).GetMethod("CreateNew")!;
                body = tb.DefineMethod(baseMethod.Name, baseMethod.Attributes, baseMethod.ReturnType, Type.EmptyTypes);
                il = body.GetILGenerator();
                il.Emit(OpCodes.Newobj, ctor);
                il.Emit(OpCodes.Ret);
                tb.DefineMethodOverride(body, baseMethod);
            }

            baseMethod = typeof(RuntimeTypeAccessor).GetProperty("Type", BindingFlags.NonPublic | BindingFlags.Instance)!.GetGetMethod(true)!;
            body = tb.DefineMethod(baseMethod.Name, baseMethod.Attributes & ~MethodAttributes.Abstract, baseMethod.ReturnType, Type.EmptyTypes);
            il = body.GetILGenerator();
            il.Emit(OpCodes.Ldtoken, type);
            il.Emit(OpCodes.Call, typeof(Type).GetMethod("GetTypeFromHandle")!);
            il.Emit(OpCodes.Ret);
            tb.DefineMethodOverride(body, baseMethod);

            var accessor = (RuntimeTypeAccessor)Activator.CreateInstance(tb.CreateTypeInfo()!.AsType(), map)!;
            accessor.SetAccessible(readable, writable);
            return accessor;
        }

        private static void Cast(ILGenerator il, Type type, bool valueAsPointer)
        {
            if (type == typeof(object)) { }
            else if (type.IsValueType)
            {
                if (valueAsPointer)
                {
                    il.Emit(OpCodes.Unbox, type);
                }
                else
                {
                    il.Emit(OpCodes.Unbox_Any, type);
                }
            }
            else
            {
                il.Emit(OpCodes.Castclass, type);
            }
        }

        /// <summary>
        /// Get or set the value of a named member on the target instance
        /// </summary>
        public abstract object? this[object target, string name]
        {
            get;
            set;
        }
    }
}