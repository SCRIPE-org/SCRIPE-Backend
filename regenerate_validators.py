import os
import re

def build_cache(src_dir):
    cache = {}
    print("Building cache of C# classes/records...")
    for root, _, files in os.walk(src_dir):
        for file in files:
            if file.endswith(".cs"):
                file_path = os.path.join(root, file)
                try:
                    with open(file_path, "r", encoding="utf-8") as f:
                        content = f.read()
                        
                    # find all classes or records
                    matches = re.finditer(r"\b(?:class|record|struct|interface)\s+([a-zA-Z0-9_]+)\b", content)
                    for match in matches:
                        class_name = match.group(1)
                        # Store only the first found occurrence to speed up
                        if class_name not in cache:
                            cache[class_name] = (file_path, content)
                except Exception:
                    pass
    print(f"Cache built with {len(cache)} entries.")
    return cache

def extract_properties(command_content, class_name):
    # Try to find record definition like: public record X(Guid Id, string Name)
    record_pattern = re.compile(rf"record\s+{class_name}\s*\((.*?)\)", re.DOTALL)
    match = record_pattern.search(command_content)
    properties = []
    
    if match:
        params_str = match.group(1)
        # Split by comma but ignore commas inside <>
        parts = re.split(r',\s*(?![^<>]*\>)', params_str)
        for part in parts:
            part = part.strip()
            if not part: continue
            # Handle optional parameters like string? Name = null
            part = part.split('=')[0].strip()
            # Split into type and name (last part is name)
            tokens = part.split()
            if len(tokens) >= 2:
                name = tokens[-1]
                type_ = " ".join(tokens[:-1])
                properties.append((name, type_))
    
    # Check for properties in class like: public string Name { get; set; }
    prop_pattern = re.compile(r"public\s+([a-zA-Z0-9_<>\[\]\?]+)\s+([a-zA-Z0-9_]+)\s*\{")
    for p_match in prop_pattern.finditer(command_content):
        type_ = p_match.group(1)
        name = p_match.group(2)
        if type_ not in ["class", "record", "struct", "enum", "interface"]:
            if not any(p[0] == name for p in properties):
                properties.append((name, type_))
            
    return properties

def generate_rules(properties):
    rules = []
    for name, type_ in properties:
        # clean type
        t = type_.replace("?", "").strip()
        
        rule = f"            RuleFor(v => v.{name})"
        
        is_optional = "?" in type_ or "null" in type_
        
        # Simple basic rules
        if "string" in t.lower():
            if not is_optional:
                rule += ".NotEmpty()"
            if "Id" not in name and "Description" not in name and "Notes" not in name:
                rule += ".MaximumLength(200)"
            elif "Description" in name or "Notes" in name:
                rule += ".MaximumLength(2000)"
        elif "Guid" in t and not is_optional:
            rule += ".NotEmpty()"
        elif "IEnumerable" in t or "List" in t or "[]" in t or "Array" in t or "Collection" in t:
            if not is_optional:
                rule += ".NotNull()"
        
        if rule != f"            RuleFor(v => v.{name})":
            if is_optional and ("string" in t.lower() or "IEnumerable" in t or "List" in t or "[]" in t):
                 rule += f".When(v => v.{name} != null)"
                 
            rules.append(rule + ";")
    return rules

def process_validators(src_dir):
    cache = build_cache(src_dir)
    
    validator_pattern = re.compile(r"class\s+([a-zA-Z0-9_]+Validator)\s*:\s*AbstractValidator<([a-zA-Z0-9_]+)>")
    namespace_pattern = re.compile(r"namespace\s+([^;]+);")
    
    modified_count = 0
    
    for root, _, files in os.walk(src_dir):
        for file in files:
            if file.endswith("Validator.cs") or file.endswith("Validators.cs"):
                file_path = os.path.join(root, file)
                try:
                    with open(file_path, "r", encoding="utf-8") as f:
                        content = f.read()
                        
                    # Find all validators in this file
                    validators = validator_pattern.findall(content)
                    if not validators:
                        continue
                        
                    ns_match = namespace_pattern.search(content)
                    ns = ns_match.group(1) if ns_match else "Core.Application"
                    
                    new_classes = []
                    for val_class, cmd_class in validators:
                        cmd_content = None
                        if cmd_class in cache:
                            cmd_content = cache[cmd_class][1]
                            
                        rules = []
                        if cmd_content:
                            props = extract_properties(cmd_content, cmd_class)
                            rules = generate_rules(props)
                            
                        rules_str = "\n".join(rules) if rules else "            // Specific rules were not generated"
                        
                        class_def = f"""
/// <summary>
/// Validator for {cmd_class}.
/// </summary>
public sealed class {val_class} : AbstractValidator<{cmd_class}>
{{
    public {val_class}()
    {{
{rules_str}
    }}
}}"""
                        new_classes.append(class_def)
                        
                    if new_classes:
                        # Extract usings
                        using_pattern = re.compile(r"using\s+[a-zA-Z0-9_\.]+;")
                        usings = set(using_pattern.findall(content))
                        usings.add("using FluentValidation;")
                        usings_str = "\n".join(sorted(usings))
                        
                        new_content = f"{usings_str}\n\nnamespace {ns};\n" + "\n".join(new_classes) + "\n"
                        with open(file_path, "w", encoding="utf-8") as f:
                            f.write(new_content)
                        modified_count += 1
                        
                except Exception as e:
                    print(f"Error processing {file_path}: {e}")

    print(f"Modified {modified_count} validator files.")

process_validators("D:/01_PROJECTS/SCRIPE/SCRIPE-Backend/src")
