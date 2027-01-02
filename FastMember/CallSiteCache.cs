using System.Collections;
using System.Runtime.CompilerServices;
using System;
using Microsoft.CSharp.RuntimeBinder;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace FastMember
{
    internal static class CallSiteCache
    {
        private static readonly Hashtable getters = new Hashtable(), setters = new Hashtable();

        // The DLR is large, and is mostly kept by trimming if anything uses it, so without dynamic code only
        // ExpandoObject (or anything else that is also a dictionary) is supported
        private static IDictionary<string, object> AsDictionary(object target) => target as IDictionary<string, object>
            ?? throw new PlatformNotSupportedException($"Dynamic objects of type '{target?.GetType()}' are not supported, because code can't be created at runtime on this platform.");

        private const string Justification = "Dynamic objects provide their own members";

        [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = Justification)]
        internal static object GetValue(string name, object target)
        {
            if (!RuntimeFeature.IsDynamicCodeSupported)
            {
                return AsDictionary(target).TryGetValue(name, out var value) ? value
                    : throw new RuntimeBinderException($"'{target.GetType()}' does not contain a definition for '{name}'");
            }

            CallSite<Func<CallSite, object, object>> callSite = (CallSite<Func<CallSite, object, object>>)getters[name];
            if (callSite == null)
            {
                CallSite<Func<CallSite, object, object>> newSite = CallSite<Func<CallSite, object, object>>.Create(Binder.GetMember(CSharpBinderFlags.None, name, typeof(CallSiteCache), new CSharpArgumentInfo[] { CSharpArgumentInfo.Create(CSharpArgumentInfoFlags.None, null) }));
                lock (getters)
                {
                    callSite = (CallSite<Func<CallSite, object, object>>)getters[name];
                    if (callSite == null)
                    {
                        getters[name] = callSite = newSite;
                    }
                }
            }
            return callSite.Target(callSite, target);
        }
        [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = Justification)]
        internal static void SetValue(string name, object target, object value)
        {
            if (!RuntimeFeature.IsDynamicCodeSupported)
            {
                AsDictionary(target)[name] = value;
                return;
            }

            CallSite<Func<CallSite, object, object, object>> callSite = (CallSite<Func<CallSite, object, object, object>>)setters[name];
            if (callSite == null)
            {
                CallSite<Func<CallSite, object, object, object>> newSite = CallSite<Func<CallSite, object, object, object>>.Create(Binder.SetMember(CSharpBinderFlags.None, name, typeof(CallSiteCache), new CSharpArgumentInfo[] { CSharpArgumentInfo.Create(CSharpArgumentInfoFlags.None, null), CSharpArgumentInfo.Create(CSharpArgumentInfoFlags.UseCompileTimeType, null) }));
                lock (setters)
                {
                    callSite = (CallSite<Func<CallSite, object, object, object>>)setters[name];
                    if (callSite == null)
                    {
                        setters[name] = callSite = newSite;
                    }
                }
            }
            callSite.Target(callSite, target, value);
        }
        
    }
}