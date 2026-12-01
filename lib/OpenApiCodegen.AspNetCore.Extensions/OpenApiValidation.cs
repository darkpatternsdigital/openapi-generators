#if NET11_0_OR_GREATER
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using DarkPatterns.OpenApiCodegen.AspNetCore.Extensions;
using DarkPatterns.OpenApiCodegen.Json.Extensions;
using Microsoft.Extensions.Validation;

namespace DarkPatterns.OpenApiCodegen.AspNetCore.Extensions
{
	/// <summary>A generated model that describes how to validate itself</summary>
	public interface IOpenApiValidatable
	{
		IValidatableTypeInfo OpenApiValidation { get; }
	}

	/// <summary>Validates a generated model's properties, and the generated models they contain</summary>
	public sealed class OpenApiValidatableType<T>(params OpenApiValidatableProperty<T>[] properties) : IValidatableTypeInfo
	{
		public void Validate(object? value, ValidateContext context)
		{
			ArgumentNullException.ThrowIfNull(context);
			if (value is T model)
				foreach (var property in properties)
					property.Validate(model, context);
		}

		public Task ValidateAsync(object? value, ValidateContext context, CancellationToken cancellationToken)
		{
			Validate(value, context);
			return Task.CompletedTask;
		}

		public bool TryFindProperty(string propertyName, ValidationOptions validationOptions, [NotNullWhen(true)] out IValidatablePropertyInfo? validatablePropertyInfo)
		{
			validatablePropertyInfo = properties.FirstOrDefault(property => property.Name == propertyName);
			return validatablePropertyInfo != null;
		}
	}

	/// <summary>A generated model's property: its name in the OpenAPI document, how to read it, and its validation attributes</summary>
	public sealed class OpenApiValidatableProperty<T>(string name, Func<T, object?> getValue, params ValidationAttribute[] attributes) : IValidatablePropertyInfo
	{
		public string Name => name;

		public void Validate(object? containingObject, ValidateContext context)
		{
			ArgumentNullException.ThrowIfNull(context);
			if (containingObject is T model)
				Validate(model, context);
		}

		public Task ValidateAsync(object? containingObject, ValidateContext context, CancellationToken cancellationToken)
		{
			Validate(containingObject, context);
			return Task.CompletedTask;
		}

		internal void Validate(T model, ValidateContext context)
		{
			var value = getValue(model);
			var path = OpenApiValidation.Append(context.CurrentValidationPath, name);
			OpenApiValidation.ValidateAttributes(name, path, value, model!, attributes, context);
			OpenApiValidation.ValidateNested(value, path, context);
		}
	}

	/// <summary>
	/// Validates generated models, and generated Minimal API parameters marked with <see cref="OpenApiParameterAttribute"/>
	/// </summary>
	public sealed class OpenApiValidatableInfoResolver : IValidatableInfoResolver
	{
		public bool TryGetValidatableTypeInfo(Type type, [NotNullWhen(true)] out IValidatableTypeInfo? validatableTypeInfo)
		{
			ArgumentNullException.ThrowIfNull(type);
			validatableTypeInfo = typeof(IOpenApiValidatable).IsAssignableFrom(type) ? ModelTypeInfo.Instance : null;
			return validatableTypeInfo != null;
		}

		public bool TryGetValidatableParameterInfo(ParameterInfo parameterInfo, [NotNullWhen(true)] out IValidatableParameterInfo? validatableParameterInfo)
		{
			ArgumentNullException.ThrowIfNull(parameterInfo);
			validatableParameterInfo = parameterInfo.GetCustomAttribute<OpenApiParameterAttribute>() is { } parameter
				? new ValidatableParameter(parameter.Name, parameter.EmptyIsMissing, [.. parameterInfo.GetCustomAttributes<ValidationAttribute>()])
				: null;
			return validatableParameterInfo != null;
		}

		// The validation each model describes
		private sealed class ModelTypeInfo : IValidatableTypeInfo
		{
			public static readonly ModelTypeInfo Instance = new();

			public void Validate(object? value, ValidateContext context) =>
				(value as IOpenApiValidatable)?.OpenApiValidation.Validate(value, context);

			public Task ValidateAsync(object? value, ValidateContext context, CancellationToken cancellationToken)
			{
				Validate(value, context);
				return Task.CompletedTask;
			}

			public bool TryFindProperty(string propertyName, ValidationOptions validationOptions, [NotNullWhen(true)] out IValidatablePropertyInfo? validatablePropertyInfo)
			{
				validatablePropertyInfo = null;
				return false;
			}
		}

		private sealed class ValidatableParameter(string name, bool emptyIsMissing, ValidationAttribute[] attributes) : IValidatableParameterInfo
		{
			public void Validate(object? value, ValidateContext context)
			{
				ArgumentNullException.ThrowIfNull(context);
				if (value is IOpenApiValue bound)
				{
					if (!bound.HasValue)
						return;
					value = bound.Value;
				}
				if (emptyIsMissing && value is "")
					return;
				OpenApiValidation.ValidateAttributes(name, name, value, value ?? new object(), attributes, context);
				// A body's model is validated from the root
				OpenApiValidation.ValidateNested(value, "", context);
			}

			public Task ValidateAsync(object? value, ValidateContext context, CancellationToken cancellationToken)
			{
				Validate(value, context);
				return Task.CompletedTask;
			}
		}
	}

	internal static class OpenApiValidation
	{
		// An empty name, as for a oneOf case, keeps the path
		public static string Append(string? path, string name) => string.IsNullOrEmpty(path) ? name : name.Length == 0 ? path : $"{path}.{name}";

		public static void ValidateAttributes(string name, string path, object? value, object container, ValidationAttribute[] attributes, ValidateContext context)
		{
			if (attributes.Length == 0)
				return;
			// String keywords on an enum apply to its schema value, which a generated enum's TypeConverter writes
			if (value is Enum)
				value = System.ComponentModel.TypeDescriptor.GetConverter(value).ConvertToInvariantString(value);
			var validationContext = new ValidationContext(container, context.ServiceProvider, null) { DisplayName = name, MemberName = name };
			foreach (var attribute in attributes)
			{
				if (attribute.GetValidationResult(value, validationContext) is { } result && result != ValidationResult.Success)
					context.AddValidationError(new ValidationError { Name = name, Path = path, ErrorMessage = result.ErrorMessage ?? $"The field {name} is invalid.", Container = container });
			}
		}

		// Validates the generated models a value contains: the value itself, the values of a map, or the items of a
		// collection, at any depth
		public static void ValidateNested(object? value, string path, ValidateContext context)
		{
			value = value is IOptional<object?> optional ? optional.Value : value;
			if (value is IOpenApiValidatable model)
				Validate(model, path, context);
			else if (value is IDictionary map)
			{
				foreach (DictionaryEntry entry in map)
					ValidateNested(entry.Value, $"{path}[{entry.Key}]", context);
			}
			else if (value is IEnumerable items and not string)
			{
				var index = 0;
				foreach (var item in items)
					ValidateNested(item, $"{path}[{index++}]", context);
			}
		}

		private static void Validate(IOpenApiValidatable model, string path, ValidateContext context)
		{
			if (context.CurrentDepth >= context.ValidationOptions.MaxDepth)
				throw new InvalidOperationException($"The maximum validation depth of {context.ValidationOptions.MaxDepth} was reached at '{path}'.");
			var (previousPath, previousDepth) = (context.CurrentValidationPath, context.CurrentDepth);
			context.CurrentValidationPath = path;
			context.CurrentDepth = previousDepth + 1;
			try
			{
				model.OpenApiValidation.Validate(model, context);
			}
			finally
			{
				context.CurrentValidationPath = previousPath;
				context.CurrentDepth = previousDepth;
			}
		}
	}
}

namespace Microsoft.Extensions.DependencyInjection
{
	public static class OpenApiValidationServiceCollectionExtensions
	{
		/// <summary>
		/// Adds validation (<c>AddValidation</c>) for the Minimal API endpoints and models that DarkPatterns.OpenApiCodegen.CSharp generates
		/// </summary>
		public static IServiceCollection AddOpenApiValidation(this IServiceCollection services) =>
			services.AddValidation(options => options.Resolvers.Insert(0, new OpenApiValidatableInfoResolver()));
	}
}
#endif
