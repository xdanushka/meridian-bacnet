namespace Bacnet.Core;

/// <summary>
/// A specific error code within a BACnet error class.
/// Defined in ASHRAE 135 Clause 18.
/// </summary>
/// <remarks>
/// Enumerated values 0-255 are reserved for ASHRAE.
/// Values 256-65535 may be used by others subject to the procedures in Clause 23.
/// </remarks>
public enum BacnetErrorCode : ushort
{
    // -----------------------------------------------
    // Valid for all error classes
    // -----------------------------------------------

    /// <summary>Other/unspecified error.</summary>
    Other = 0,

    // -----------------------------------------------
    // Error Class - Security
    // -----------------------------------------------

    /// <summary>Authentication failure.</summary>
    AuthenticationFailed = 1,

    /// <summary>Device configuration is in progress; try again later.</summary>
    ConfigurationInProgress = 2,

    /// <summary>The device is busy and cannot process the request.</summary>
    DeviceBusy = 3,

    /// <summary>Dynamic creation of objects is not supported.</summary>
    DynamicCreationNotSupported = 4,

    /// <summary>File access is denied.</summary>
    FileAccessDenied = 5,

    /// <summary>Incompatible security levels.</summary>
    IncompatibleSecurityLevels = 6,

    /// <summary>Inconsistent parameters were provided.</summary>
    InconsistentParameters = 7,

    /// <summary>Inconsistent selection criterion.</summary>
    InconsistentSelectionCriterion = 8,

    /// <summary>Invalid data type.</summary>
    InvalidDataType = 9,

    /// <summary>Invalid file access method.</summary>
    InvalidFileAccessMethod = 10,

    /// <summary>Invalid file start position.</summary>
    InvalidFileStartPosition = 11,

    /// <summary>Invalid operator name.</summary>
    InvalidOperatorName = 12,

    /// <summary>Invalid parameter data type.</summary>
    InvalidParameterDataType = 13,

    /// <summary>Invalid time stamp.</summary>
    InvalidTimeStamp = 14,

    /// <summary>Key generation error.</summary>
    KeyGenerationError = 15,

    /// <summary>Missing required parameter.</summary>
    MissingRequiredParameter = 16,

    /// <summary>No objects of the specified type are supported.</summary>
    NoObjectsOfSpecifiedType = 17,

    /// <summary>No space available to create a new object.</summary>
    NoSpaceForObject = 18,

    /// <summary>No space to add a list element.</summary>
    NoSpaceToAddListElement = 19,

    /// <summary>No space to write the requested property value.</summary>
    NoSpaceToWriteProperty = 20,

    /// <summary>No VT sessions are available.</summary>
    NoVtSessionsAvailable = 21,

    /// <summary>Property is not a list.</summary>
    PropertyIsNotAList = 22,

    /// <summary>Object deletion is not permitted.</summary>
    ObjectDeletionNotPermitted = 23,

    /// <summary>Object identifier already exists on this device.</summary>
    ObjectIdentifierAlreadyExists = 24,

    /// <summary>An operational problem prevented execution.</summary>
    OperationalProblem = 25,

    /// <summary>Password failure.</summary>
    PasswordFailure = 26,

    /// <summary>Read access denied.</summary>
    ReadAccessDenied = 27,

    /// <summary>Security is not supported on this device.</summary>
    SecurityNotSupported = 28,

    /// <summary>Service request denied.</summary>
    ServiceRequestDenied = 29,

    /// <summary>Timeout.</summary>
    Timeout = 30,

    /// <summary>Unknown object.</summary>
    UnknownObject = 31,

    /// <summary>Unknown property.</summary>
    UnknownProperty = 32,

    /// <summary>Reserved.</summary>
    Reserved1 = 33,

    /// <summary>Unknown VT class.</summary>
    UnknownVtClass = 34,

    /// <summary>Unknown VT session.</summary>
    UnknownVtSession = 35,

    /// <summary>Unsupported object type.</summary>
    UnsupportedObjectType = 36,

    /// <summary>Value out of range.</summary>
    ValueOutOfRange = 37,

    /// <summary>VT session already closed.</summary>
    VtSessionAlreadyClosed = 38,

    /// <summary>VT session termination failure.</summary>
    VtSessionTerminationFailure = 39,

    /// <summary>Write access denied.</summary>
    WriteAccessDenied = 40,

    /// <summary>Character set is not supported.</summary>
    CharacterSetNotSupported = 41,

    /// <summary>Invalid array index.</summary>
    InvalidArrayIndex = 42,

    /// <summary>COV subscription failed.</summary>
    CovSubscriptionFailed = 43,

    /// <summary>Property is not a COV property.</summary>
    NotCovProperty = 44,

    /// <summary>Optional functionality is not supported.</summary>
    OptionalFunctionalityNotSupported = 45,

    /// <summary>Invalid configuration data.</summary>
    InvalidConfigurationData = 46,

    /// <summary>Data type is not supported for this property.</summary>
    DatatypeNotSupported = 47,

    /// <summary>Duplicate name already exists.</summary>
    DuplicateName = 48,

    /// <summary>Duplicate object ID already exists.</summary>
    DuplicateObjectId = 49,

    /// <summary>The property is not an array.</summary>
    PropertyIsNotAnArray = 50,

    // -----------------------------------------------
    // Abort codes
    // -----------------------------------------------

    /// <summary>Abort: buffer overflow.</summary>
    AbortBufferOverflow = 51,

    /// <summary>Abort: invalid APDU in current state.</summary>
    AbortInvalidApduInThisState = 52,

    /// <summary>Abort: preempted by higher priority task.</summary>
    AbortPreemptedByHigherPriorityTask = 53,

    /// <summary>Abort: segmentation not supported.</summary>
    AbortSegmentationNotSupported = 54,

    /// <summary>Abort: proprietary reason.</summary>
    AbortProprietary = 55,

    /// <summary>Abort: other reason.</summary>
    AbortOther = 56,

    // -----------------------------------------------
    // Additional codes from later addenda
    // -----------------------------------------------

    /// <summary>Invalid tag encountered.</summary>
    InvalidTag = 57,

    /// <summary>Network is down.</summary>
    NetworkDown = 58,

    // -----------------------------------------------
    // Reject codes
    // -----------------------------------------------

    /// <summary>Reject: buffer overflow.</summary>
    RejectBufferOverflow = 59,

    /// <summary>Reject: inconsistent parameters.</summary>
    RejectInconsistentParameters = 60,

    /// <summary>Reject: invalid parameter data type.</summary>
    RejectInvalidParameterDataType = 61,

    /// <summary>Reject: invalid tag.</summary>
    RejectInvalidTag = 62,

    /// <summary>Reject: missing required parameter.</summary>
    RejectMissingRequiredParameter = 63,

    /// <summary>Reject: parameter out of range.</summary>
    RejectParameterOutOfRange = 64,

    /// <summary>Reject: too many arguments.</summary>
    RejectTooManyArguments = 65,

    /// <summary>Reject: undefined enumeration value.</summary>
    RejectUndefinedEnumeration = 66,

    /// <summary>Reject: unrecognized service.</summary>
    RejectUnrecognizedService = 67,

    /// <summary>Reject: proprietary reason.</summary>
    RejectProprietary = 68,

    /// <summary>Reject: other reason.</summary>
    RejectOther = 69,

    // -----------------------------------------------
    // Network / routing codes
    // -----------------------------------------------

    /// <summary>Unknown device.</summary>
    UnknownDevice = 70,

    /// <summary>Unknown route to destination device.</summary>
    UnknownRoute = 71,

    /// <summary>Value was never initialized.</summary>
    ValueNotInitialized = 72,

    /// <summary>Invalid event state for the requested transition.</summary>
    InvalidEventState = 73,

    /// <summary>No alarm is configured on this object.</summary>
    NoAlarmConfigured = 74,

    /// <summary>Log buffer is full.</summary>
    LogBufferFull = 75,

    /// <summary>Logged value has been purged.</summary>
    LoggedValuePurged = 76,

    /// <summary>No property was specified.</summary>
    NoPropertySpecified = 77,

    /// <summary>Not configured for triggered logging.</summary>
    NotConfiguredForTriggeredLogging = 78,

    /// <summary>Unknown COV subscription.</summary>
    UnknownSubscription = 79,

    /// <summary>Parameter out of range.</summary>
    ParameterOutOfRange = 80,

    /// <summary>List element not found.</summary>
    ListElementNotFound = 81,

    /// <summary>Busy.</summary>
    Busy = 82,

    /// <summary>Communication is disabled.</summary>
    CommunicationDisabled = 83,

    /// <summary>Operation succeeded.</summary>
    Success = 84,

    // -----------------------------------------------
    // Security / addressing codes (addenda)
    // -----------------------------------------------

    /// <summary>Access denied.</summary>
    AccessDenied = 85,

    /// <summary>Bad destination address.</summary>
    BadDestinationAddress = 86,

    /// <summary>Bad destination device ID.</summary>
    BadDestinationDeviceId = 87,

    /// <summary>Bad message signature.</summary>
    BadSignature = 88,

    /// <summary>Bad source address.</summary>
    BadSourceAddress = 89,

    /// <summary>Bad timestamp in message.</summary>
    BadTimestamp = 90,

    /// <summary>Cannot use the specified key.</summary>
    CannotUseKey = 91,

    /// <summary>Cannot verify the message ID.</summary>
    CannotVerifyMessageId = 92,

    /// <summary>Correct key revision.</summary>
    CorrectKeyRevision = 93,

    /// <summary>Destination device ID is required.</summary>
    DestinationDeviceIdRequired = 94,

    /// <summary>Duplicate message received.</summary>
    DuplicateMessage = 95,

    /// <summary>Encryption is not configured.</summary>
    EncryptionNotConfigured = 96,

    /// <summary>Encryption is required.</summary>
    EncryptionRequired = 97,

    /// <summary>Incorrect key used.</summary>
    IncorrectKey = 98,

    /// <summary>Invalid key data.</summary>
    InvalidKeyData = 99,

    /// <summary>Key update is in progress.</summary>
    KeyUpdateInProgress = 100,

    /// <summary>Malformed message received.</summary>
    MalformedMessage = 101,

    /// <summary>Not the key server.</summary>
    NotKeyServer = 102,

    /// <summary>Security is not configured.</summary>
    SecurityNotConfigured = 103,

    /// <summary>Source security required.</summary>
    SourceSecurityRequired = 104,

    /// <summary>Too many keys.</summary>
    TooManyKeys = 105,

    /// <summary>Unknown authentication type.</summary>
    UnknownAuthenticationType = 106,

    /// <summary>Unknown key.</summary>
    UnknownKey = 107,

    /// <summary>Unknown key revision.</summary>
    UnknownKeyRevision = 108,

    /// <summary>Unknown source message.</summary>
    UnknownSourceMessage = 109,

    /// <summary>Not a router to the destination network.</summary>
    NotRouterToDnet = 110,

    /// <summary>Router is busy.</summary>
    RouterBusy = 111,

    /// <summary>Unknown network message type.</summary>
    UnknownNetworkMessage = 112,

    /// <summary>Message too long.</summary>
    MessageTooLong = 113,

    /// <summary>Security error.</summary>
    SecurityError = 114,

    /// <summary>Addressing error.</summary>
    AddressingError = 115,

    /// <summary>Write to BDT failed.</summary>
    WriteBdtFailed = 116,

    /// <summary>Read from BDT failed.</summary>
    ReadBdtFailed = 117,

    /// <summary>Register foreign device failed.</summary>
    RegisterForeignDeviceFailed = 118,

    /// <summary>Read from FDT failed.</summary>
    ReadFdtFailed = 119,

    /// <summary>Delete FDT entry failed.</summary>
    DeleteFdtEntryFailed = 120,

    /// <summary>Distribute broadcast to network failed.</summary>
    DistributeBroadcastFailed = 121,

    /// <summary>Unknown file size.</summary>
    UnknownFileSize = 122,

    /// <summary>Abort: APDU too long.</summary>
    AbortApduTooLong = 123,

    /// <summary>Abort: application exceeded reply time.</summary>
    AbortApplicationExceededReplyTime = 124,

    /// <summary>Abort: out of resources.</summary>
    AbortOutOfResources = 125,

    /// <summary>Abort: TSM timeout.</summary>
    AbortTsmTimeout = 126,

    /// <summary>Abort: window size out of range.</summary>
    AbortWindowSizeOutOfRange = 127,

    /// <summary>File is full.</summary>
    FileFull = 128,

    /// <summary>Inconsistent configuration.</summary>
    InconsistentConfiguration = 129,

    /// <summary>Inconsistent object type.</summary>
    InconsistentObjectType = 130,

    /// <summary>Internal error.</summary>
    InternalError = 131,

    /// <summary>Not configured.</summary>
    NotConfigured = 132,

    /// <summary>Out of memory.</summary>
    OutOfMemory = 133,

    /// <summary>Value too long.</summary>
    ValueTooLong = 134,

    /// <summary>Abort: insufficient security.</summary>
    AbortInsufficientSecurity = 135,

    /// <summary>Abort: security error.</summary>
    AbortSecurityError = 136,

    /// <summary>Duplicate entry in a list or array.</summary>
    DuplicateEntry = 137,

    // 135-2020 additions, BACnet/SC (Annex AB) and 135-2024 authorization codes
    /// <summary>138 - invalid-value-in-this-state</summary>
    InvalidValueInThisState = 138,
    /// <summary>139 - invalid-operation-in-this-state</summary>
    InvalidOperationInThisState = 139,
    /// <summary>140 - list-item-not-numbered</summary>
    ListItemNotNumbered = 140,
    /// <summary>141 - list-item-not-timestamped</summary>
    ListItemNotTimestamped = 141,
    /// <summary>142 - invalid-data-encoding</summary>
    InvalidDataEncoding = 142,
    /// <summary>143 - bvlc-function-unknown</summary>
    BvlcFunctionUnknown = 143,
    /// <summary>144 - bvlc-proprietary-function-unknown</summary>
    BvlcProprietaryFunctionUnknown = 144,
    /// <summary>145 - header-encoding-error</summary>
    HeaderEncodingError = 145,
    /// <summary>146 - header-not-understood</summary>
    HeaderNotUnderstood = 146,
    /// <summary>147 - message-incomplete</summary>
    MessageIncomplete = 147,
    /// <summary>148 - not-a-bacnet-sc-hub</summary>
    NotABacnetScHub = 148,
    /// <summary>149 - payload-expected</summary>
    PayloadExpected = 149,
    /// <summary>150 - unexpected-data</summary>
    UnexpectedData = 150,
    /// <summary>151 - node-duplicate-vmac</summary>
    NodeDuplicateVmac = 151,
    /// <summary>152 - http-unexpected-response-code</summary>
    HttpUnexpectedResponseCode = 152,
    /// <summary>153 - http-no-upgrade</summary>
    HttpNoUpgrade = 153,
    /// <summary>154 - http-resource-not-local</summary>
    HttpResourceNotLocal = 154,
    /// <summary>155 - http-proxy-authentication-failed</summary>
    HttpProxyAuthenticationFailed = 155,
    /// <summary>156 - http-response-timeout</summary>
    HttpResponseTimeout = 156,
    /// <summary>157 - http-response-syntax-error</summary>
    HttpResponseSyntaxError = 157,
    /// <summary>158 - http-response-value-error</summary>
    HttpResponseValueError = 158,
    /// <summary>159 - http-response-missing-header</summary>
    HttpResponseMissingHeader = 159,
    /// <summary>160 - http-websocket-header-error</summary>
    HttpWebsocketHeaderError = 160,
    /// <summary>161 - http-upgrade-required</summary>
    HttpUpgradeRequired = 161,
    /// <summary>162 - http-upgrade-error</summary>
    HttpUpgradeError = 162,
    /// <summary>163 - http-temporary-unavailable</summary>
    HttpTemporaryUnavailable = 163,
    /// <summary>164 - http-not-a-server</summary>
    HttpNotAServer = 164,
    /// <summary>165 - http-error</summary>
    HttpError = 165,
    /// <summary>166 - websocket-scheme-not-supported</summary>
    WebsocketSchemeNotSupported = 166,
    /// <summary>167 - websocket-unknown-control-message</summary>
    WebsocketUnknownControlMessage = 167,
    /// <summary>168 - websocket-close-error</summary>
    WebsocketCloseError = 168,
    /// <summary>169 - websocket-closed-by-peer</summary>
    WebsocketClosedByPeer = 169,
    /// <summary>170 - websocket-endpoint-leaves</summary>
    WebsocketEndpointLeaves = 170,
    /// <summary>171 - websocket-protocol-error</summary>
    WebsocketProtocolError = 171,
    /// <summary>172 - websocket-data-not-accepted</summary>
    WebsocketDataNotAccepted = 172,
    /// <summary>173 - websocket-closed-abnormally</summary>
    WebsocketClosedAbnormally = 173,
    /// <summary>174 - websocket-data-inconsistent</summary>
    WebsocketDataInconsistent = 174,
    /// <summary>175 - websocket-data-against-policy</summary>
    WebsocketDataAgainstPolicy = 175,
    /// <summary>176 - websocket-frame-too-long</summary>
    WebsocketFrameTooLong = 176,
    /// <summary>177 - websocket-extension-missing</summary>
    WebsocketExtensionMissing = 177,
    /// <summary>178 - websocket-request-unavailable</summary>
    WebsocketRequestUnavailable = 178,
    /// <summary>179 - websocket-error</summary>
    WebsocketError = 179,
    /// <summary>180 - tls-client-certificate-error</summary>
    TlsClientCertificateError = 180,
    /// <summary>181 - tls-server-certificate-error</summary>
    TlsServerCertificateError = 181,
    /// <summary>182 - tls-client-authentication-failed</summary>
    TlsClientAuthenticationFailed = 182,
    /// <summary>183 - tls-server-authentication-failed</summary>
    TlsServerAuthenticationFailed = 183,
    /// <summary>184 - tls-client-certificate-expired</summary>
    TlsClientCertificateExpired = 184,
    /// <summary>185 - tls-server-certificate-expired</summary>
    TlsServerCertificateExpired = 185,
    /// <summary>186 - tls-client-certificate-revoked</summary>
    TlsClientCertificateRevoked = 186,
    /// <summary>187 - tls-server-certificate-revoked</summary>
    TlsServerCertificateRevoked = 187,
    /// <summary>188 - tls-error</summary>
    TlsError = 188,
    /// <summary>189 - dns-unavailable</summary>
    DnsUnavailable = 189,
    /// <summary>190 - dns-name-resolution-failed</summary>
    DnsNameResolutionFailed = 190,
    /// <summary>191 - dns-resolver-failure</summary>
    DnsResolverFailure = 191,
    /// <summary>192 - dns-error</summary>
    DnsError = 192,
    /// <summary>193 - tcp-connect-timeout</summary>
    TcpConnectTimeout = 193,
    /// <summary>194 - tcp-connection-refused</summary>
    TcpConnectionRefused = 194,
    /// <summary>195 - tcp-closed-by-local</summary>
    TcpClosedByLocal = 195,
    /// <summary>196 - tcp-closed-other</summary>
    TcpClosedOther = 196,
    /// <summary>197 - tcp-error</summary>
    TcpError = 197,
    /// <summary>198 - ip-address-not-reachable</summary>
    IpAddressNotReachable = 198,
    /// <summary>199 - ip-error</summary>
    IpError = 199,
    /// <summary>200 - certificate-expired</summary>
    CertificateExpired = 200,
    /// <summary>201 - certificate-invalid</summary>
    CertificateInvalid = 201,
    /// <summary>202 - certificate-malformed</summary>
    CertificateMalformed = 202,
    /// <summary>203 - certificate-revoked</summary>
    CertificateRevoked = 203,
    /// <summary>204 - unknown-security-key</summary>
    UnknownSecurityKey = 204,
    /// <summary>205 - referenced-port-in-error</summary>
    ReferencedPortInError = 205,
    /// <summary>206 - not-enabled</summary>
    NotEnabled = 206,
    /// <summary>207 - adjust-scope-required</summary>
    AdjustScopeRequired = 207,
    /// <summary>208 - auth-scope-required</summary>
    AuthScopeRequired = 208,
    /// <summary>209 - bind-scope-required</summary>
    BindScopeRequired = 209,
    /// <summary>210 - config-scope-required</summary>
    ConfigScopeRequired = 210,
    /// <summary>211 - control-scope-required</summary>
    ControlScopeRequired = 211,
    /// <summary>212 - extended-scope-required</summary>
    ExtendedScopeRequired = 212,
    /// <summary>213 - incorrect-client</summary>
    IncorrectClient = 213,
    /// <summary>214 - install-scope-required</summary>
    InstallScopeRequired = 214,
    /// <summary>215 - insufficient-scope</summary>
    InsufficientScope = 215,
    /// <summary>216 - no-default-scope</summary>
    NoDefaultScope = 216,
    /// <summary>217 - no-policy</summary>
    NoPolicy = 217,
    /// <summary>218 - revoked-token</summary>
    RevokedToken = 218,
    /// <summary>219 - override-scope-required</summary>
    OverrideScopeRequired = 219,
    /// <summary>220 - inactive-token</summary>
    InactiveToken = 220,
    /// <summary>221 - unknown-audience</summary>
    UnknownAudience = 221,
    /// <summary>222 - unknown-client</summary>
    UnknownClient = 222,
    /// <summary>223 - unknown-scope</summary>
    UnknownScope = 223,
    /// <summary>224 - view-scope-required</summary>
    ViewScopeRequired = 224,
    /// <summary>225 - incorrect-audience</summary>
    IncorrectAudience = 225,
    /// <summary>226 - incorrect-client-origin</summary>
    IncorrectClientOrigin = 226,
    /// <summary>227 - invalid-array-size</summary>
    InvalidArraySize = 227,
    /// <summary>228 - incorrect-issuer</summary>
    IncorrectIssuer = 228,
    /// <summary>229 - invalid-token</summary>
    InvalidToken = 229,

    // -----------------------------------------------
    // Proprietary range
    // -----------------------------------------------

    /// <summary>First value in the proprietary vendor-defined range.</summary>
    ProprietaryFirst = 256,

    /// <summary>Last value in the proprietary vendor-defined range.</summary>
    ProprietaryLast = 65535
}
