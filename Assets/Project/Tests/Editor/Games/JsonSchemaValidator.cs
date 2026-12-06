using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace Chang.Games.Contracts.Tests
{
    public class JsonSchemaValidator
    {
        private readonly JObject _root;

        public JsonSchemaValidator(JObject schema)
        {
            _root = schema;
        }

        public static JsonSchemaValidator FromFile(string path) => new(JObject.Parse(File.ReadAllText(path)));

        public List<string> Validate(JToken instance)
        {
            var errors = new List<string>();
            Check(_root, instance, "$", errors);
            return errors;
        }

        private bool IsValid(JObject schema, JToken instance)
        {
            var errors = new List<string>();
            Check(schema, instance, "$", errors);
            return errors.Count == 0;
        }

        private void Check(JObject schema, JToken value, string path, List<string> errors)
        {
            if (schema["$ref"] is JValue reference)
                Check(Resolve((string)reference), value, path, errors);

            if (schema["const"] is JToken constant && !JToken.DeepEquals(constant, value))
                errors.Add($"{path}: expected const {constant}, got {value}");

            if (schema["enum"] is JArray options && !options.Any(o => JToken.DeepEquals(o, value)))
                errors.Add($"{path}: {value} is not one of {options}");

            if (schema["type"] is JValue type && !TypeMatches((string)type, value))
            {
                errors.Add($"{path}: expected {type}, got {value.Type}");
                return;
            }

            if (schema["allOf"] is JArray all)
            {
                foreach (JObject sub in all)
                    Check(sub, value, path, errors);
            }

            if (schema["not"] is JObject not && IsValid(not, value))
                errors.Add($"{path}: matches a forbidden schema");

            if (schema["if"] is JObject condition && IsValid(condition, value) && schema["then"] is JObject then)
                Check(then, value, path, errors);

            if (value.Type == JTokenType.String)
            {
                string text = (string)value;
                if (schema["minLength"] != null && text.Length < (int)schema["minLength"])
                    errors.Add($"{path}: shorter than {schema["minLength"]}");
                if (schema["pattern"] != null && !Regex.IsMatch(text, (string)schema["pattern"]))
                    errors.Add($"{path}: '{text}' does not match {schema["pattern"]}");
            }

            if ((value.Type == JTokenType.Integer || value.Type == JTokenType.Float) && schema["minimum"] != null
                && (double)value < (double)schema["minimum"])
                errors.Add($"{path}: {value} is below {schema["minimum"]}");

            if (value is JObject obj)
                CheckObject(schema, obj, path, errors);

            if (value is JArray array && schema["items"] is JObject items)
            {
                for (int i = 0; i < array.Count; i++)
                    Check(items, array[i], $"{path}[{i}]", errors);
            }
        }

        private void CheckObject(JObject schema, JObject obj, string path, List<string> errors)
        {
            if (schema["required"] is JArray required)
            {
                foreach (string name in required.Select(r => (string)r).Where(name => obj[name] == null))
                    errors.Add($"{path}: missing required '{name}'");
            }

            var properties = schema["properties"] as JObject;
            foreach (JProperty property in obj.Properties())
            {
                string child = $"{path}.{property.Name}";
                if (properties?[property.Name] is JObject propertySchema)
                    Check(propertySchema, property.Value, child, errors);
                else if (schema["additionalProperties"] is JObject additional)
                    Check(additional, property.Value, child, errors);

                if (schema["propertyNames"] is JObject names)
                    Check(names, new JValue(property.Name), $"{child}(name)", errors);
            }
        }

        private JObject Resolve(string reference)
        {
            JToken node = _root;
            foreach (string part in reference.TrimStart('#', '/').Split('/'))
                node = node[part];
            return (JObject)node;
        }

        private static bool TypeMatches(string type, JToken value) => type switch
        {
            "object" => value.Type == JTokenType.Object,
            "array" => value.Type == JTokenType.Array,
            "string" => value.Type == JTokenType.String,
            "boolean" => value.Type == JTokenType.Boolean,
            "integer" => value.Type == JTokenType.Integer,
            "number" => value.Type == JTokenType.Integer || value.Type == JTokenType.Float,
            _ => true,
        };
    }
}
