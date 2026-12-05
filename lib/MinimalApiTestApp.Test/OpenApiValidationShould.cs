#if NET11_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using DarkPatterns.OpenApiCodegen.AspNetCore.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Validation;
using Xunit;

namespace DarkPatterns.OpenApiCodegen.Server.MinimalApi.TestApp;

/// <summary>
/// The validation in DarkPatterns.OpenApiCodegen.AspNetCore.Extensions, with hand-written models in the shape the
/// generator emits
/// </summary>
public class OpenApiValidationShould
{
	private sealed record Item(int Count) : IOpenApiValidatable
	{
		private static readonly OpenApiValidatableType<Item> validation = new([new("count", value => value.Count, new RangeAttribute(1, 10))]);
		public IValidatableTypeInfo OpenApiValidation => validation;
	}

	private sealed record Container(Dictionary<string, Item> Map, IEnumerable<IEnumerable<Item>> Nested) : IOpenApiValidatable
	{
		private static readonly OpenApiValidatableType<Container> validation = new([
			new("map", value => value.Map),
			new("nested", value => value.Nested),
		]);
		public IValidatableTypeInfo OpenApiValidation => validation;
	}

	private static IReadOnlyDictionary<string, IReadOnlyList<ValidationError>> Validate(object value)
	{
		var options = new ValidationOptions();
		options.Resolvers.Insert(0, new OpenApiValidatableInfoResolver());
		var context = new ValidateContext { ValidationOptions = options, ServiceProvider = new ServiceCollection().BuildServiceProvider() };
		Assert.True(options.TryGetValidatableTypeInfo(value.GetType(), out var typeInfo));
		typeInfo.Validate(value, context);
		return context.ValidationErrors ?? new Dictionary<string, IReadOnlyList<ValidationError>>();
	}

	[Fact]
	public void Validate_models_in_maps_and_nested_arrays()
	{
		var errors = Validate(new Container(
			new() { ["a"] = new(5), ["b"] = new(0) },
			[[new(5)], [new(5), new(11)]]));

		Assert.Equal(["map[b].count", "nested[1][1].count"], errors.Keys.Order());
	}

	[Fact]
	public void Treat_an_empty_optional_form_field_as_missing()
	{
		var parameter = typeof(OpenApiValidationShould).GetMethod(nameof(FormHandler), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetParameters()[0];
		var options = new ValidationOptions();
		options.Resolvers.Insert(0, new OpenApiValidatableInfoResolver());
		var context = new ValidateContext { ValidationOptions = options, ServiceProvider = new ServiceCollection().BuildServiceProvider() };
		Assert.True(options.TryGetValidatableParameterInfo(parameter, out var parameterInfo));

		parameterInfo.Validate("", context);
		parameterInfo.Validate("a", context);

		Assert.Equal(["nickname"], (context.ValidationErrors?.Keys ?? []).ToArray());
	}

	private static void FormHandler([OpenApiParameter("nickname", EmptyIsMissing = true), MinLength(2)] string? nickname) => GC.KeepAlive(nickname);

	[Fact]
	public void Validate_enums_by_their_schema_values()
	{
		var parameter = typeof(OpenApiValidationShould).GetMethod(nameof(EnumHandler), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetParameters()[0];
		var options = new ValidationOptions();
		options.Resolvers.Insert(0, new OpenApiValidatableInfoResolver());
		var context = new ValidateContext { ValidationOptions = options, ServiceProvider = new ServiceCollection().BuildServiceProvider() };
		Assert.True(options.TryGetValidatableParameterInfo(parameter, out var parameterInfo));

		parameterInfo.Validate(Color.DarkRed, context);

		Assert.Null(context.ValidationErrors);
	}

	private static void EnumHandler([OpenApiParameter("color"), RegularExpression("^[a-z-]+$"), MaxLength(8)] Color color) => GC.KeepAlive(color);

	// A generated enum: its TypeConverter reads and writes its schema values
	[System.ComponentModel.TypeConverter(typeof(ColorConverter))]
	private enum Color { DarkRed }

	private sealed class ColorConverter : System.ComponentModel.TypeConverter
	{
		public override bool CanConvertTo(System.ComponentModel.ITypeDescriptorContext? context, Type? destinationType) => destinationType == typeof(string);

		public override object? ConvertTo(System.ComponentModel.ITypeDescriptorContext? context, System.Globalization.CultureInfo? culture, object? value, Type destinationType) =>
			value is Color.DarkRed ? "dark-red" : base.ConvertTo(context, culture, value, destinationType);
	}
}
#endif
