import os
import re

def process_validators(src_path):
    print("Finding all commands and validators...")
    commands = {}
    
    # 1. First, parse all Command records to get their properties
    for root, _, files in os.walk(src_path):
        for file in files:
            if file.endswith("Commands.cs") or file.endswith("Command.cs") or "CommandHandlers" in file:
                path = os.path.join(root, file)
                try:
                    with open(path, 'r', encoding='utf-8-sig') as f:
                        content = f.read()
                except Exception as e:
                    continue
                
                # Match records
                # e.g. public sealed record CreateBusinessUnitCommand(string Name, string? ParentBusinessUnitId) : ICommand;
                # We need to handle multi-line record declarations.
                record_matches = re.finditer(r'public\s+(?:sealed\s+)?record\s+(\w+)\s*\((.*?)\)', content, re.DOTALL)
                for match in record_matches:
                    cmd_name = match.group(1)
                    props_str = match.group(2)
                    
                    if not cmd_name.endswith("Command"):
                        continue
                        
                    props = []
                    # Parse properties, they are comma separated but could have attributes
                    # simple split by comma
                    for prop_part in props_str.split(','):
                        prop_part = prop_part.strip()
                        if not prop_part:
                            continue
                        
                        # remove attributes like [JsonProperty]
                        prop_part = re.sub(r'\[.*?\]', '', prop_part).strip()
                        
                        parts = prop_part.split()
                        if len(parts) >= 2:
                            prop_type = parts[-2]
                            prop_name = parts[-1]
                            props.append((prop_type, prop_name))
                            
                    commands[cmd_name] = props

    print(f"Found {len(commands)} commands.")
    
    # 2. Update Validators
    validators_updated = 0
    for root, _, files in os.walk(src_path):
        for file in files:
            if file.endswith("Validator.cs") or file.endswith("Validators.cs"):
                path = os.path.join(root, file)
                try:
                    with open(path, 'r', encoding='utf-8-sig') as f:
                        content = f.read()
                except Exception as e:
                    continue
                
                new_content = content
                
                # Find all validator classes
                class_matches = list(re.finditer(r'public\s+(?:sealed\s+)?class\s+(\w+Validator)\s*:\s*AbstractValidator<(\w+)>', new_content))
                
                # We need to rewrite the constructor of each validator
                for match in class_matches:
                    val_name = match.group(1)
                    cmd_name = match.group(2)
                    
                    if cmd_name not in commands:
                        continue
                        
                    # Find constructor
                    cons_pattern = rf'public\s+{val_name}\s*\(\)\s*{{(.*?)}}'
                    cons_match = re.search(cons_pattern, new_content, re.DOTALL)
                    if not cons_match:
                        continue
                        
                    # Generate new rules
                    rules = []
                    for prop_type, prop_name in commands[cmd_name]:
                        rule = f"RuleFor(v => v.{prop_name})"
                        
                        is_nullable = prop_type.endswith('?')
                        base_type = prop_type.rstrip('?')
                        
                        if base_type == 'string':
                            if not is_nullable:
                                rule += ".NotEmpty().MaximumLength(200);"
                            else:
                                rule += ".MaximumLength(200);"
                        elif base_type in ['Guid', 'int', 'decimal', 'double', 'float', 'long']:
                            if not is_nullable:
                                rule += ".NotEmpty();"
                            else:
                                # Nullable value types don't strictly need NotEmpty if they are optional, but if present we could validate.
                                # Let's just leave it empty or add a basic check
                                continue
                        elif base_type == 'byte[]':
                            if not is_nullable:
                                rule += ".NotEmpty();"
                            else:
                                continue
                        else:
                            # Could be an enum or complex object
                            if not is_nullable:
                                rule += ".NotNull();"
                            else:
                                continue
                                
                        if not rule.endswith(';'):
                            rule += ';'
                        
                        if rule != f"RuleFor(v => v.{prop_name});":
                            rules.append(f"            {rule}")
                            
                    # Some commands have properties defined as `{ get; set; }` inside the record body, 
                    # let's add common ones like RowVersion manually
                    # In BusinessUnitCommands, RowVersion is in the body. We can't parse the body easily with regex but we can add it if it's a known property.
                    # Wait, many commands use IHasRestrictableFields, which doesn't enforce RowVersion, but optimistic concurrency does.
                    
                    if "Update" in cmd_name:
                        rules.append(f"            // RowVersion is commonly required for updates")
                        rules.append(f"            // RuleFor(v => v.RowVersion).NotEmpty();")

                    rules_str = "\n".join(rules)
                    if rules_str.strip():
                        # Replace the constructor body
                        old_cons_body = cons_match.group(1)
                        # We just want to replace the content of the constructor entirely.
                        new_cons_body = "\n" + rules_str + "\n        "
                        
                        # Replace in new_content
                        # Be careful with replace if constructor bodies are identical, but we can do substring replacement
                        start = cons_match.start(1)
                        end = cons_match.end(1)
                        new_content = new_content[:start] + new_cons_body + new_content[end:]
                        validators_updated += 1
                        
                if new_content != content:
                    with open(path, 'w', encoding='utf-8-sig') as f:
                        f.write(new_content)

    print(f"Updated {validators_updated} validators.")

if __name__ == '__main__':
    src_path = r'D:\01_PROJECTS\SCRIPE\SCRIPE-Backend\src'
    process_validators(src_path)
