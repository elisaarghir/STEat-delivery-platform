using CoreWCF.Channels;

namespace gateway;

public class RawContentTypeMapper : WebContentTypeMapper
{
    public override WebContentFormat GetMessageFormatForContentType(string contentType) => WebContentFormat.Raw;
}
