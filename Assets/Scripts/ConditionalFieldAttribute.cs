// ConditionalFieldAttribute comes from MyBox (https://github.com/Deadcows/MyBox), used under the MIT License:
//
// Copyright (c) 2018 Andrew Rumak
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.
//
// It lives in EC.Internal so it does not clash with projects that also use MyBox.

using System;
using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace EC.Internal
{
	[AttributeUsage(AttributeTargets.Field)]
	public class ConditionalFieldAttribute : PropertyAttribute
	{
		private readonly string _propertyToCheck;
		private readonly object _compareValue;

		public ConditionalFieldAttribute(string propertyToCheck, object compareValue = null)
		{
			_propertyToCheck = propertyToCheck;
			_compareValue = compareValue;
		}

#if UNITY_EDITOR
		public bool CheckBehaviourPropertyVisible(MonoBehaviour behaviour, string propertyName)
		{
			if (string.IsNullOrEmpty(_propertyToCheck)) return true;

			var so = new SerializedObject(behaviour);
			var property = so.FindProperty(propertyName);

			return CheckPropertyVisible(property);
		}


		public bool CheckPropertyVisible(SerializedProperty property)
		{
			var conditionProperty = FindRelativeProperty(property, _propertyToCheck);
			if (conditionProperty == null) return true;


			//Debug.Log(property.name + " " + property.isArray);

			bool isBoolMatch = conditionProperty.propertyType == SerializedPropertyType.Boolean &&
			                   conditionProperty.boolValue;
			string compareStringValue = _compareValue != null ? _compareValue.ToString().ToUpper() : "NULL";
			if (isBoolMatch && compareStringValue == "FALSE") isBoolMatch = false;

			string conditionPropertyStringValue = AsStringValue(conditionProperty).ToUpper();
			bool objectMatch = compareStringValue == conditionPropertyStringValue;

			bool notVisible = !isBoolMatch && !objectMatch;
			return !notVisible;
		}

		private SerializedProperty FindRelativeProperty(SerializedProperty property, string toGet)
		{
			if (property.depth == 0) return property.serializedObject.FindProperty(toGet);

			var path = property.propertyPath.Replace(".Array.data[", "[");
			var elements = path.Split('.');

			var nestedProperty = NestedPropertyOrigin(property, elements);

			// if nested property is null = we hit an array property
			if (nestedProperty == null)
			{
				var cleanPath = path.Substring(0, path.IndexOf('['));
				var arrayProp = property.serializedObject.FindProperty(cleanPath);
				if (_warningsPool.Contains(arrayProp.exposedReferenceValue)) return null;
				var target = arrayProp.serializedObject.targetObject;
				var who = string.Format("Property <color=brown>{0}</color> in object <color=brown>{1}</color> caused: ", arrayProp.name,
					target.name);

				Debug.LogWarning(who + "Array fields is not supported by [ConditionalFieldAttribute]", target);
				_warningsPool.Add(arrayProp.exposedReferenceValue);
				return null;
			}

			return nestedProperty.FindPropertyRelative(toGet);
		}

		// For [Serialized] types with [Conditional] fields
		private SerializedProperty NestedPropertyOrigin(SerializedProperty property, string[] elements)
		{
			SerializedProperty parent = null;

			for (int i = 0; i < elements.Length - 1; i++)
			{
				var element = elements[i];
				int index = -1;
				if (element.Contains("["))
				{
					index = Convert.ToInt32(element.Substring(element.IndexOf("[", StringComparison.Ordinal))
						.Replace("[", "").Replace("]", ""));
					element = element.Substring(0, element.IndexOf("[", StringComparison.Ordinal));
				}

				parent = i == 0
					? property.serializedObject.FindProperty(element)
					: parent.FindPropertyRelative(element);

				if (index >= 0) parent = parent.GetArrayElementAtIndex(index);
			}

			return parent;
		}


		private string AsStringValue(SerializedProperty prop)
		{
			switch (prop.propertyType)
			{
				case SerializedPropertyType.String:
					return prop.stringValue;

				case SerializedPropertyType.Character:
				case SerializedPropertyType.Integer:
					if (prop.type == "char") return Convert.ToChar(prop.intValue).ToString();
					return prop.intValue.ToString();

				case SerializedPropertyType.ObjectReference:
					return prop.objectReferenceValue != null ? prop.objectReferenceValue.ToString() : "null";

				case SerializedPropertyType.Boolean:
					return prop.boolValue.ToString();

				case SerializedPropertyType.Enum:
					return prop.enumNames[prop.enumValueIndex];

				default:
					return string.Empty;
			}
		}

		//This pool is used to prevent spamming with warning messages
		//One message per property
		readonly HashSet<object> _warningsPool = new HashSet<object>();
#endif
	}
}
#if UNITY_EDITOR
namespace EC.Internal
{
	[CustomPropertyDrawer(typeof(ConditionalFieldAttribute))]
	public class ConditionalFieldAttributeDrawer : PropertyDrawer
	{
		private ConditionalFieldAttribute Attribute
		{
			get { return _attribute ?? (_attribute = attribute as ConditionalFieldAttribute); }
		}

		private ConditionalFieldAttribute _attribute;

		private bool _toShow = true;

		public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
		{
			_toShow = Attribute.CheckPropertyVisible(property);

			return _toShow ? EditorGUI.GetPropertyHeight(property) : 0;
		}

		public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
		{
			if (_toShow) EditorGUI.PropertyField(position, property, label, true);
		}
	}
}

#endif