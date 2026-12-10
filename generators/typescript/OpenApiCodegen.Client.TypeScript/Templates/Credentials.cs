using DarkPatterns.OpenApiCodegen.Handlebars.Templates;

namespace DarkPatterns.OpenApiCodegen.Client.TypeScript.Templates;

public record CredentialsTemplate(
	PartialHeader Header,
	CredentialScheme[] Schemes
);

public record CredentialScheme(
	string SchemeName,
	string? Description,
	// header, query, cookie or authorization
	string In,
	// The header, query parameter or cookie name of an apiKey scheme
	string? ParameterName,
	// The Authorization scheme, such as Bearer, of http, oauth2 and openIdConnect schemes
	string? AuthorizationScheme
);
