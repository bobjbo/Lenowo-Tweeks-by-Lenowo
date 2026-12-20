
public class DefaultEnumAttribute<T>(T defaultValue) : Attribute where T : unmanaged, Enum
{
	public T DefaultValue = defaultValue;
}
