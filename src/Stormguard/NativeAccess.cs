using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace LocalStormguard;

internal static class NativeAccess
{
	private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private static readonly Dictionary<Type, Dictionary<string, FieldInfo>> FieldCache = new Dictionary<Type, Dictionary<string, FieldInfo>>();

	internal static object Get(object owner, string name, Type declaring = null)
	{
		return CachedField(declaring ?? owner.GetType(), name).GetValue(owner);
	}

	internal static void Set(object owner, string name, object value, Type declaring = null)
	{
		CachedField(declaring ?? owner.GetType(), name).SetValue(owner, value);
	}

	private static FieldInfo CachedField(Type type, string name)
	{
		if (!FieldCache.TryGetValue(type, out var value))
		{
			FieldCache.Add(type, value = new Dictionary<string, FieldInfo>());
		}
		if (!value.TryGetValue(name, out var value2))
		{
			value2 = AccessTools.Field(type, name);
			if (value2 == null)
			{
				throw new MissingFieldException(type.FullName, name);
			}
			value.Add(name, value2);
		}
		return value2;
	}

	internal static object CopyManaged(object value)
	{
		if (value == null)
		{
			return null;
		}
		Type type = value.GetType();
		if (type.IsValueType || type == typeof(string) || value is UnityEngine.Object)
		{
			return value;
		}
		if (value is AnimationCurve animationCurve)
		{
			return new AnimationCurve(animationCurve.keys)
			{
				preWrapMode = animationCurve.preWrapMode,
				postWrapMode = animationCurve.postWrapMode
			};
		}
		if (value is Array array)
		{
			Array array2 = Array.CreateInstance(type.GetElementType(), array.Length);
			for (int i = 0; i < array.Length; i++)
			{
				array2.SetValue(CopyManaged(array.GetValue(i)), i);
			}
			return array2;
		}
		object obj = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(value, null);
		FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		foreach (FieldInfo fieldInfo in fields)
		{
			if (!fieldInfo.IsStatic && !fieldInfo.IsInitOnly && !typeof(Delegate).IsAssignableFrom(fieldInfo.FieldType))
			{
				fieldInfo.SetValue(obj, CopyManaged(fieldInfo.GetValue(value)));
			}
		}
		return obj;
	}
}
