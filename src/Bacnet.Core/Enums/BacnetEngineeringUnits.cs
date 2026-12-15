namespace Bacnet.Core;


/// <summary>
/// Defines the engineering units for analog and multi-state objects.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-255 and 47808-49999 are reserved for definition by ASHRAE.
/// </summary>
public enum BacnetEngineeringUnits : ushort
{
    // --- Area ---
    SquareMeters = 0,
    SquareFeet = 1,
    SquareInches = 115,
    SquareCentimeters = 116,

    // --- Electrical ---
    Milliamperes = 2,
    Amperes = 3,
    Ohms = 4,
    Volts = 5,
    Kilovolts = 6,
    Megavolts = 7,
    VoltAmperes = 8,
    KilovoltAmperes = 9,
    MegavoltAmperes = 10,
    VoltAmperesReactive = 11,
    KilovoltAmperesReactive = 12,
    MegavoltAmperesReactive = 13,
    DegreesPhase = 14,
    PowerFactor = 15,
    Milliohms = 145,
    Kilohms = 122,
    Megohms = 123,
    Millivolts = 124,
    Tesla = 175,
    Siemens = 173,
    Farads = 170,
    Henrys = 171,
    Webers = 178,

    // --- Energy ---
    Joules = 16,
    Kilojoules = 17,
    WattHours = 18,
    KilowattHours = 19,
    Btus = 20,
    Therms = 21,
    TonHours = 22,
    Megajoules = 126,
    MegawattHours = 146,
    KiloBtus = 147,
    MegaBtus = 148,

    // --- Enthalpy / Entropy ---
    JoulesPerKilogramDryAir = 23,
    BtusPerPoundDryAir = 24,
    BtusPerPound = 117,
    KilojoulesPerKilogram = 125,
    JoulesPerDegreeKelvin = 127,
    JoulesPerKilogramDegreeKelvin = 128,

    // --- Frequency ---
    CyclesPerHour = 25,
    CyclesPerMinute = 26,
    Hertz = 27,
    Kilohertz = 129,
    Megahertz = 130,
    PerMinute = 100,
    PerSecond = 101,
    PerHour = 131,

    // --- Humidity ---
    GramsOfWaterPerKilogramDryAir = 28,
    PercentRelativeHumidity = 29,

    // --- Length ---
    Millimeters = 30,
    Meters = 31,
    Inches = 32,
    Feet = 33,
    Centimeters = 118,

    // --- Light ---
    WattsPerSquareFoot = 34,
    WattsPerSquareMeter = 35,
    Lumens = 36,
    Luxes = 37,
    FootCandles = 38,

    // --- Mass ---
    Kilograms = 39,
    PoundsMass = 40,
    Tons = 41,
    Grams = 195,
    Milligrams = 196,

    // --- Mass Flow ---
    KilogramsPerSecond = 42,
    KilogramsPerMinute = 43,
    KilogramsPerHour = 44,
    PoundsMassPerMinute = 45,
    PoundsMassPerHour = 46,
    PoundsMassPerSecond = 119,
    GramsPerSecond = 154,
    GramsPerMinute = 155,
    TonsPerHour = 156,

    // --- Power ---
    Watts = 47,
    Kilowatts = 48,
    Megawatts = 49,
    BtusPerHour = 50,
    Horsepower = 51,
    TonsRefrigeration = 52,
    Milliwatts = 132,
    KiloBtusPerHour = 157,

    // --- Pressure ---
    Pascals = 53,
    Kilopascals = 54,
    Bars = 55,
    PoundsForcePerSquareInch = 56,
    CentimetersOfWater = 57,
    InchesOfWater = 58,
    MillimetersOfMercury = 59,
    CentimetersOfMercury = 60,
    InchesOfMercury = 61,
    Hectopascals = 133,
    Millibars = 134,

    // --- Temperature ---
    DegreesCelsius = 62,
    DegreesKelvin = 63,
    DegreesFahrenheit = 64,
    DegreeDaysCelsius = 65,
    DegreeDaysFahrenheit = 66,
    DeltaDegreesFahrenheit = 120,
    DeltaDegreesKelvin = 121,

    // --- Time ---
    Years = 67,
    Months = 68,
    Weeks = 69,
    Days = 70,
    Hours = 71,
    Minutes = 72,
    Seconds = 73,
    HundredthsSeconds = 158,
    Milliseconds = 159,

    // --- Velocity ---
    MetersPerSecond = 74,
    KilometersPerHour = 75,
    FeetPerSecond = 76,
    FeetPerMinute = 77,
    MilesPerHour = 78,

    // --- Volume ---
    CubicFeet = 79,
    CubicMeters = 80,
    ImperialGallons = 81,
    Liters = 82,
    UsGallons = 83,
    Milliliters = 197,

    // --- Volumetric Flow ---
    CubicFeetPerMinute = 84,
    CubicMetersPerSecond = 85,
    CubicMetersPerMinute = 165,
    LitersPerSecond = 87,
    LitersPerMinute = 88,
    UsGallonsPerMinute = 89,

    // --- Miscellaneous ---
    NoUnits = 95,
    PartsPerMillion = 96,
    PartsPerBillion = 97,
    Percent = 98,
    PercentPerSecond = 99,
    PsiPerDegreeFahrenheit = 102,
    Radians = 103,
    RevolutionsPerMinute = 104,
    Ph = 234,

    // --- Currency ---
    Currency1 = 105,
    Currency2 = 106,
    Currency3 = 107,
    Currency4 = 108,
    Currency5 = 109,
    Currency6 = 110,
    Currency7 = 111,
    Currency8 = 112,
    Currency9 = 113,
    Currency10 = 114,

    // --- Specialized / New ASHRAE Range ---
    StandardCubicFeetPerDay = 47808,
    MillionStandardCubicFeetPerDay = 47809,
    ThousandCubicFeetPerDay = 47810,
    ThousandStandardCubicFeetPerDay = 47811,
    PoundsMassPerDay = 47812,
    Millirems = 47814,
    MilliremsPerHour = 47815,
    DegreesLovibond = 47816,
    AlcoholByVolume = 47817,
    InternationalBitteringUnits = 47818,
    EuropeanBitternessUnits = 47819,
    DegreesPlato = 47820,
    SpecificGravity = 47821,
    EuropeanBrewingConvention = 47822,

    // --- Remaining units defined by ASHRAE 135-2020 and addenda (generated from the bacnet-stack bacenum.h list) ---
    /// <summary>86 - imperial-gallons-per-minute</summary>
    ImperialGallonsPerMinute = 86,
    /// <summary>90 - degrees-angular</summary>
    DegreesAngular = 90,
    /// <summary>91 - degrees-celsius-per-hour</summary>
    DegreesCelsiusPerHour = 91,
    /// <summary>92 - degrees-celsius-per-minute</summary>
    DegreesCelsiusPerMinute = 92,
    /// <summary>93 - degrees-fahrenheit-per-hour</summary>
    DegreesFahrenheitPerHour = 93,
    /// <summary>94 - degrees-fahrenheit-per-minute</summary>
    DegreesFahrenheitPerMinute = 94,
    /// <summary>135 - cubic-meters-per-hour</summary>
    CubicMetersPerHour = 135,
    /// <summary>136 - liters-per-hour</summary>
    LitersPerHour = 136,
    /// <summary>137 - kw-hours-per-square-meter</summary>
    KwHoursPerSquareMeter = 137,
    /// <summary>138 - kw-hours-per-square-foot</summary>
    KwHoursPerSquareFoot = 138,
    /// <summary>139 - megajoules-per-square-meter</summary>
    MegajoulesPerSquareMeter = 139,
    /// <summary>140 - megajoules-per-square-foot</summary>
    MegajoulesPerSquareFoot = 140,
    /// <summary>141 - watts-per-square-meter-degree-kelvin</summary>
    WattsPerSquareMeterDegreeKelvin = 141,
    /// <summary>142 - cubic-feet-per-second</summary>
    CubicFeetPerSecond = 142,
    /// <summary>143 - percent-obscuration-per-foot</summary>
    PercentObscurationPerFoot = 143,
    /// <summary>144 - percent-obscuration-per-meter</summary>
    PercentObscurationPerMeter = 144,
    /// <summary>149 - kilojoules-per-kilogram-dry-air</summary>
    KilojoulesPerKilogramDryAir = 149,
    /// <summary>150 - megajoules-per-kilogram-dry-air</summary>
    MegajoulesPerKilogramDryAir = 150,
    /// <summary>151 - kilojoules-per-degree-kelvin</summary>
    KilojoulesPerDegreeKelvin = 151,
    /// <summary>152 - megajoules-per-degree-kelvin</summary>
    MegajoulesPerDegreeKelvin = 152,
    /// <summary>153 - newton</summary>
    Newton = 153,
    /// <summary>160 - newton-meters</summary>
    NewtonMeters = 160,
    /// <summary>161 - millimeters-per-second</summary>
    MillimetersPerSecond = 161,
    /// <summary>162 - millimeters-per-minute</summary>
    MillimetersPerMinute = 162,
    /// <summary>163 - meters-per-minute</summary>
    MetersPerMinute = 163,
    /// <summary>164 - meters-per-hour</summary>
    MetersPerHour = 164,
    /// <summary>166 - meters-per-second-per-second</summary>
    MetersPerSecondPerSecond = 166,
    /// <summary>167 - amperes-per-meter</summary>
    AmperesPerMeter = 167,
    /// <summary>168 - amperes-per-square-meter</summary>
    AmperesPerSquareMeter = 168,
    /// <summary>169 - ampere-square-meters</summary>
    AmpereSquareMeters = 169,
    /// <summary>172 - ohm-meters</summary>
    OhmMeters = 172,
    /// <summary>174 - siemens-per-meter</summary>
    SiemensPerMeter = 174,
    /// <summary>176 - volts-per-degree-kelvin</summary>
    VoltsPerDegreeKelvin = 176,
    /// <summary>177 - volts-per-meter</summary>
    VoltsPerMeter = 177,
    /// <summary>179 - candelas</summary>
    Candelas = 179,
    /// <summary>180 - candelas-per-square-meter</summary>
    CandelasPerSquareMeter = 180,
    /// <summary>181 - kelvin-per-hour</summary>
    KelvinPerHour = 181,
    /// <summary>182 - kelvin-per-minute</summary>
    KelvinPerMinute = 182,
    /// <summary>183 - joule-seconds</summary>
    JouleSeconds = 183,
    /// <summary>184 - radians-per-second</summary>
    RadiansPerSecond = 184,
    /// <summary>185 - square-meters-per-newton</summary>
    SquareMetersPerNewton = 185,
    /// <summary>186 - kilograms-per-cubic-meter</summary>
    KilogramsPerCubicMeter = 186,
    /// <summary>187 - newton-seconds</summary>
    NewtonSeconds = 187,
    /// <summary>188 - newtons-per-meter</summary>
    NewtonsPerMeter = 188,
    /// <summary>189 - watts-per-meter-per-degree-kelvin</summary>
    WattsPerMeterPerDegreeKelvin = 189,
    /// <summary>190 - microsiemens</summary>
    Microsiemens = 190,
    /// <summary>191 - cubic-feet-per-hour</summary>
    CubicFeetPerHour = 191,
    /// <summary>192 - us-gallons-per-hour</summary>
    UsGallonsPerHour = 192,
    /// <summary>193 - kilometers</summary>
    Kilometers = 193,
    /// <summary>194 - micrometers</summary>
    Micrometers = 194,
    /// <summary>198 - milliliters-per-second</summary>
    MillilitersPerSecond = 198,
    /// <summary>199 - decibels</summary>
    Decibels = 199,
    /// <summary>200 - decibels-millivolt</summary>
    DecibelsMillivolt = 200,
    /// <summary>201 - decibels-volt</summary>
    DecibelsVolt = 201,
    /// <summary>202 - millisiemens</summary>
    Millisiemens = 202,
    /// <summary>203 - watt-reactive-hours</summary>
    WattReactiveHours = 203,
    /// <summary>204 - kilowatt-reactive-hours</summary>
    KilowattReactiveHours = 204,
    /// <summary>205 - megawatt-reactive-hours</summary>
    MegawattReactiveHours = 205,
    /// <summary>206 - millimeters-of-water</summary>
    MillimetersOfWater = 206,
    /// <summary>207 - per-mille</summary>
    PerMille = 207,
    /// <summary>208 - grams-per-gram</summary>
    GramsPerGram = 208,
    /// <summary>209 - kilograms-per-kilogram</summary>
    KilogramsPerKilogram = 209,
    /// <summary>210 - grams-per-kilogram</summary>
    GramsPerKilogram = 210,
    /// <summary>211 - milligrams-per-gram</summary>
    MilligramsPerGram = 211,
    /// <summary>212 - milligrams-per-kilogram</summary>
    MilligramsPerKilogram = 212,
    /// <summary>213 - grams-per-milliliter</summary>
    GramsPerMilliliter = 213,
    /// <summary>214 - grams-per-liter</summary>
    GramsPerLiter = 214,
    /// <summary>215 - milligrams-per-liter</summary>
    MilligramsPerLiter = 215,
    /// <summary>216 - micrograms-per-liter</summary>
    MicrogramsPerLiter = 216,
    /// <summary>217 - grams-per-cubic-meter</summary>
    GramsPerCubicMeter = 217,
    /// <summary>218 - milligrams-per-cubic-meter</summary>
    MilligramsPerCubicMeter = 218,
    /// <summary>219 - micrograms-per-cubic-meter</summary>
    MicrogramsPerCubicMeter = 219,
    /// <summary>220 - nanograms-per-cubic-meter</summary>
    NanogramsPerCubicMeter = 220,
    /// <summary>221 - grams-per-cubic-centimeter</summary>
    GramsPerCubicCentimeter = 221,
    /// <summary>222 - becquerels</summary>
    Becquerels = 222,
    /// <summary>223 - kilobecquerels</summary>
    Kilobecquerels = 223,
    /// <summary>224 - megabecquerels</summary>
    Megabecquerels = 224,
    /// <summary>225 - gray</summary>
    Gray = 225,
    /// <summary>226 - milligray</summary>
    Milligray = 226,
    /// <summary>227 - microgray</summary>
    Microgray = 227,
    /// <summary>228 - sieverts</summary>
    Sieverts = 228,
    /// <summary>229 - millisieverts</summary>
    Millisieverts = 229,
    /// <summary>230 - microsieverts</summary>
    Microsieverts = 230,
    /// <summary>231 - microsieverts-per-hour</summary>
    MicrosievertsPerHour = 231,
    /// <summary>232 - decibels-a</summary>
    DecibelsA = 232,
    /// <summary>233 - nephelometric-turbidity-unit</summary>
    NephelometricTurbidityUnit = 233,
    /// <summary>235 - grams-per-square-meter</summary>
    GramsPerSquareMeter = 235,
    /// <summary>236 - minutes-per-degree-kelvin</summary>
    MinutesPerDegreeKelvin = 236,
    /// <summary>237 - ohm-meter-squared-per-meter</summary>
    OhmMeterSquaredPerMeter = 237,
    /// <summary>238 - ampere-seconds</summary>
    AmpereSeconds = 238,
    /// <summary>239 - volt-ampere-hours</summary>
    VoltAmpereHours = 239,
    /// <summary>240 - kilovolt-ampere-hours</summary>
    KilovoltAmpereHours = 240,
    /// <summary>241 - megavolt-ampere-hours</summary>
    MegavoltAmpereHours = 241,
    /// <summary>242 - volt-ampere-reactive-hours</summary>
    VoltAmpereReactiveHours = 242,
    /// <summary>243 - kilovolt-ampere-reactive-hours</summary>
    KilovoltAmpereReactiveHours = 243,
    /// <summary>244 - megavolt-ampere-reactive-hours</summary>
    MegavoltAmpereReactiveHours = 244,
    /// <summary>245 - volt-square-hours</summary>
    VoltSquareHours = 245,
    /// <summary>246 - ampere-square-hours</summary>
    AmpereSquareHours = 246,
    /// <summary>247 - joule-per-hours</summary>
    JoulePerHours = 247,
    /// <summary>248 - cubic-feet-per-day</summary>
    CubicFeetPerDay = 248,
    /// <summary>249 - cubic-meters-per-day</summary>
    CubicMetersPerDay = 249,
    /// <summary>250 - watt-hours-per-cubic-meter</summary>
    WattHoursPerCubicMeter = 250,
    /// <summary>251 - joules-per-cubic-meter</summary>
    JoulesPerCubicMeter = 251,
    /// <summary>252 - mole-percent</summary>
    MolePercent = 252,
    /// <summary>253 - pascal-seconds</summary>
    PascalSeconds = 253,
    /// <summary>254 - million-standard-cubic-feet-per-minute</summary>
    MillionStandardCubicFeetPerMinute = 254,
    /// <summary>47823 - per-day</summary>
    PerDay = 47823,
    /// <summary>47824 - per-millisecond</summary>
    PerMillisecond = 47824,
    /// <summary>47825 - yards</summary>
    Yards = 47825,
    /// <summary>47826 - miles</summary>
    Miles = 47826,
    /// <summary>47827 - nautical-miles</summary>
    NauticalMiles = 47827,
    /// <summary>47828 - nanograms</summary>
    Nanograms = 47828,
    /// <summary>47829 - micrograms</summary>
    Micrograms = 47829,
    /// <summary>47830 - metric-tonnes</summary>
    MetricTonnes = 47830,
    /// <summary>47831 - short-tons</summary>
    ShortTons = 47831,
    /// <summary>47832 - long-tons</summary>
    LongTons = 47832,
    /// <summary>47833 - grams-per-hour</summary>
    GramsPerHour = 47833,
    /// <summary>47834 - grams-per-day</summary>
    GramsPerDay = 47834,
    /// <summary>47835 - kilograms-per-day</summary>
    KilogramsPerDay = 47835,
    /// <summary>47836 - short-tons-per-second</summary>
    ShortTonsPerSecond = 47836,
    /// <summary>47837 - short-tons-per-minute</summary>
    ShortTonsPerMinute = 47837,
    /// <summary>47838 - short-tons-per-hour</summary>
    ShortTonsPerHour = 47838,
    /// <summary>47839 - short-tons-per-day</summary>
    ShortTonsPerDay = 47839,
    /// <summary>47840 - metric-tonnes-per-second</summary>
    MetricTonnesPerSecond = 47840,
    /// <summary>47841 - metric-tonnes-per-minute</summary>
    MetricTonnesPerMinute = 47841,
    /// <summary>47842 - metric-tonnes-per-hour</summary>
    MetricTonnesPerHour = 47842,
    /// <summary>47843 - metric-tonnes-per-day</summary>
    MetricTonnesPerDay = 47843,
    /// <summary>47844 - long-tons-per-second</summary>
    LongTonsPerSecond = 47844,
    /// <summary>47845 - long-tons-per-minute</summary>
    LongTonsPerMinute = 47845,
    /// <summary>47846 - long-tons-per-hour</summary>
    LongTonsPerHour = 47846,
    /// <summary>47847 - long-tons-per-day</summary>
    LongTonsPerDay = 47847,
    /// <summary>47848 - btus-per-second</summary>
    BtusPerSecond = 47848,
    /// <summary>47849 - btus-per-minute</summary>
    BtusPerMinute = 47849,
    /// <summary>47850 - btus-per-day</summary>
    BtusPerDay = 47850,
    /// <summary>47851 - kilo-btus-per-second</summary>
    KiloBtusPerSecond = 47851,
    /// <summary>47852 - kilo-btus-per-minute</summary>
    KiloBtusPerMinute = 47852,
    /// <summary>47853 - kilo-btus-per-day</summary>
    KiloBtusPerDay = 47853,
    /// <summary>47854 - mega-btus-per-second</summary>
    MegaBtusPerSecond = 47854,
    /// <summary>47855 - mega-btus-per-minute</summary>
    MegaBtusPerMinute = 47855,
    /// <summary>47856 - mega-btus-per-hour</summary>
    MegaBtusPerHour = 47856,
    /// <summary>47857 - mega-btus-per-day</summary>
    MegaBtusPerDay = 47857,
    /// <summary>47858 - joules-per-second</summary>
    JoulesPerSecond = 47858,
    /// <summary>47859 - joules-per-minute</summary>
    JoulesPerMinute = 47859,
    /// <summary>47860 - joules-per-day</summary>
    JoulesPerDay = 47860,
    /// <summary>47861 - kilojoules-per-second</summary>
    KilojoulesPerSecond = 47861,
    /// <summary>47862 - kilojoules-per-minute</summary>
    KilojoulesPerMinute = 47862,
    /// <summary>47863 - kilojoules-per-hour</summary>
    KilojoulesPerHour = 47863,
    /// <summary>47864 - kilojoules-per-day</summary>
    KilojoulesPerDay = 47864,
    /// <summary>47865 - megajoules-per-second</summary>
    MegajoulesPerSecond = 47865,
    /// <summary>47866 - megajoules-per-minute</summary>
    MegajoulesPerMinute = 47866,
    /// <summary>47867 - megajoules-per-hour</summary>
    MegajoulesPerHour = 47867,
    /// <summary>47868 - megajoules-per-day</summary>
    MegajoulesPerDay = 47868,
    /// <summary>47869 - degrees-celsius-per-day</summary>
    DegreesCelsiusPerDay = 47869,
    /// <summary>47870 - kelvin-per-day</summary>
    KelvinPerDay = 47870,
    /// <summary>47871 - degrees-fahrenheit-per-day</summary>
    DegreesFahrenheitPerDay = 47871,
    /// <summary>47872 - delta-degrees-celsius</summary>
    DeltaDegreesCelsius = 47872,
    /// <summary>47873 - million-cubic-feet-per-minute</summary>
    MillionCubicFeetPerMinute = 47873,
    /// <summary>47874 - million-cubic-feet-per-day</summary>
    MillionCubicFeetPerDay = 47874,
    /// <summary>47875 - imperial-gallons-per-second</summary>
    ImperialGallonsPerSecond = 47875,
    /// <summary>47876 - imperial-gallons-per-hour</summary>
    ImperialGallonsPerHour = 47876,
    /// <summary>47877 - imperial-gallons-per-day</summary>
    ImperialGallonsPerDay = 47877,
    /// <summary>47878 - liters-per-day</summary>
    LitersPerDay = 47878,
    /// <summary>47879 - us-gallons-per-second</summary>
    UsGallonsPerSecond = 47879,
    /// <summary>47880 - us-gallons-per-day</summary>
    UsGallonsPerDay = 47880,
    /// <summary>47881 - percent-per-minute</summary>
    PercentPerMinute = 47881,
    /// <summary>47882 - percent-per-hour</summary>
    PercentPerHour = 47882,
    /// <summary>47883 - percent-per-day</summary>
    PercentPerDay = 47883,
    /// <summary>47884 - per-million</summary>
    PerMillion = 47884,
    /// <summary>47885 - per-billion</summary>
    PerBillion = 47885,
    /// <summary>47886 - micrograms-per-gram</summary>
    MicrogramsPerGram = 47886,
    /// <summary>47887 - nanograms-per-gram</summary>
    NanogramsPerGram = 47887,
    /// <summary>47888 - micrograms-per-kilogram</summary>
    MicrogramsPerKilogram = 47888,
    /// <summary>47889 - nanograms-per-kilogram</summary>
    NanogramsPerKilogram = 47889,
    /// <summary>47890 - milligrams-per-milliliter</summary>
    MilligramsPerMilliliter = 47890,
    /// <summary>47891 - micrograms-per-milliliter</summary>
    MicrogramsPerMilliliter = 47891,
    /// <summary>47892 - nanograms-per-milliliter</summary>
    NanogramsPerMilliliter = 47892,
    /// <summary>47893 - kilograms-per-liter</summary>
    KilogramsPerLiter = 47893,
    /// <summary>47894 - nanograms-per-liter</summary>
    NanogramsPerLiter = 47894,
    /// <summary>47895 - milligrams-per-cubic-centimeter</summary>
    MilligramsPerCubicCentimeter = 47895,
    /// <summary>47896 - micrograms-per-cubic-centimeter</summary>
    MicrogramsPerCubicCentimeter = 47896,
    /// <summary>47897 - nanograms-per-cubic-centimeter</summary>
    NanogramsPerCubicCentimeter = 47897,
    /// <summary>47898 - btu-per-hour-per-watt</summary>
    BtuPerHourPerWatt = 47898,
    /// <summary>47899 - btu-per-watt-hour-seasonal</summary>
    BtuPerWattHourSeasonal = 47899,
    /// <summary>47900 - coefficient-of-performance</summary>
    CoefficientOfPerformance = 47900,
    /// <summary>47901 - coefficient-of-performance-seasonal</summary>
    CoefficientOfPerformanceSeasonal = 47901,
    /// <summary>47902 - kilowatt-per-ton-refrigeration</summary>
    KilowattPerTonRefrigeration = 47902,
    /// <summary>47903 - lumens-per-watt</summary>
    LumensPerWatt = 47903,
    /// <summary>47904 - pound-force-feet</summary>
    PoundForceFeet = 47904,
    /// <summary>47905 - pound-force-inches</summary>
    PoundForceInches = 47905,
    /// <summary>47906 - ounce-force-inches</summary>
    OunceForceInches = 47906,
    /// <summary>47907 - pounds-force-per-square-inch-absolute</summary>
    PoundsForcePerSquareInchAbsolute = 47907,
    /// <summary>47908 - pounds-force-per-square-inch-gauge</summary>
    PoundsForcePerSquareInchGauge = 47908,
    /// <summary>47909 - microsiemens-per-centimeter</summary>
    MicrosiemensPerCentimeter = 47909,
    /// <summary>47910 - millisiemens-per-centimeter</summary>
    MillisiemensPerCentimeter = 47910,
    /// <summary>47911 - millisiemens-per-meter</summary>
    MillisiemensPerMeter = 47911,
    /// <summary>47912 - millions-of-us-gallons</summary>
    MillionsOfUsGallons = 47912,
    /// <summary>47913 - millions-of-imperial-gallons</summary>
    MillionsOfImperialGallons = 47913,
    /// <summary>47914 - milliliters-per-minute</summary>
    MillilitersPerMinute = 47914,
    /// <summary>47915 - mils-per-year</summary>
    MilsPerYear = 47915,
    /// <summary>47916 - millimeters-per-year</summary>
    MillimetersPerYear = 47916,
    /// <summary>47917 - pulses-per-minute</summary>
    PulsesPerMinute = 47917,
    /// <summary>47918 - active-energy-pulse-value</summary>
    ActiveEnergyPulseValue = 47918,
    /// <summary>47919 - reactive-energy-pulse-value</summary>
    ReactiveEnergyPulseValue = 47919,
    /// <summary>47920 - apparent-energy-pulse-value</summary>
    ApparentEnergyPulseValue = 47920,
    /// <summary>47921 - volt-squared-hour-pulse-value</summary>
    VoltSquaredHourPulseValue = 47921,
    /// <summary>47922 - ampere-squared-hour-pulse-value</summary>
    AmpereSquaredHourPulseValue = 47922,
    /// <summary>47923 - cubic-meter-pulse-value</summary>
    CubicMeterPulseValue = 47923,
    /// <summary>47924 - gigawatts</summary>
    Gigawatts = 47924,
    /// <summary>47925 - gigajoules</summary>
    Gigajoules = 47925,
    /// <summary>47926 - terajoules</summary>
    Terajoules = 47926,
    /// <summary>47927 - gigawatt-hours</summary>
    GigawattHours = 47927,
    /// <summary>47928 - gigawatt-reactive-hours</summary>
    GigawattReactiveHours = 47928,
    /// <summary>47929 - bits-per-second</summary>
    BitsPerSecond = 47929,
    /// <summary>47930 - kilobits-per-second</summary>
    KilobitsPerSecond = 47930,
    /// <summary>47931 - megabits-per-second</summary>
    MegabitsPerSecond = 47931,
    /// <summary>47932 - gigabits-per-second</summary>
    GigabitsPerSecond = 47932,
    /// <summary>47933 - bytes-per-second</summary>
    BytesPerSecond = 47933,
    /// <summary>47934 - kilobytes-per-second</summary>
    KilobytesPerSecond = 47934,
    /// <summary>47935 - megabytes-per-second</summary>
    MegabytesPerSecond = 47935,
    /// <summary>47936 - gigabytes-per-second</summary>
    GigabytesPerSecond = 47936,
    /// <summary>47937 - volume1</summary>
    Volume1 = 47937,
    /// <summary>47938 - volume2</summary>
    Volume2 = 47938,
    /// <summary>47939 - volume3</summary>
    Volume3 = 47939,
    /// <summary>47940 - volume4</summary>
    Volume4 = 47940,
    /// <summary>47941 - volume5</summary>
    Volume5 = 47941,
    /// <summary>47942 - volume6</summary>
    Volume6 = 47942,
    /// <summary>47943 - volume7</summary>
    Volume7 = 47943,
    /// <summary>47944 - volume8</summary>
    Volume8 = 47944,
    /// <summary>47945 - volume9</summary>
    Volume9 = 47945,
    /// <summary>47946 - volume10</summary>
    Volume10 = 47946,
    /// <summary>47947 - volumetric-flow1</summary>
    VolumetricFlow1 = 47947,
    /// <summary>47948 - volumetric-flow2</summary>
    VolumetricFlow2 = 47948,
    /// <summary>47949 - volumetric-flow3</summary>
    VolumetricFlow3 = 47949,
    /// <summary>47950 - volumetric-flow4</summary>
    VolumetricFlow4 = 47950,
    /// <summary>47951 - volumetric-flow5</summary>
    VolumetricFlow5 = 47951,
    /// <summary>47952 - volumetric-flow6</summary>
    VolumetricFlow6 = 47952,
    /// <summary>47953 - volumetric-flow7</summary>
    VolumetricFlow7 = 47953,
    /// <summary>47954 - volumetric-flow8</summary>
    VolumetricFlow8 = 47954,
    /// <summary>47955 - volumetric-flow9</summary>
    VolumetricFlow9 = 47955,
    /// <summary>47956 - volumetric-flow10</summary>
    VolumetricFlow10 = 47956,
    /// <summary>47958 - site-unit1</summary>
    SiteUnit1 = 47958,
    /// <summary>47959 - site-unit2</summary>
    SiteUnit2 = 47959,
    /// <summary>47960 - site-unit3</summary>
    SiteUnit3 = 47960,
    /// <summary>47961 - site-unit4</summary>
    SiteUnit4 = 47961,
    /// <summary>47962 - site-unit5</summary>
    SiteUnit5 = 47962,
    /// <summary>47963 - site-unit6</summary>
    SiteUnit6 = 47963,
    /// <summary>47964 - site-unit7</summary>
    SiteUnit7 = 47964,
    /// <summary>47965 - site-unit8</summary>
    SiteUnit8 = 47965,
    /// <summary>47966 - site-unit9</summary>
    SiteUnit9 = 47966,
    /// <summary>47967 - site-unit10</summary>
    SiteUnit10 = 47967,
    /// <summary>47968 - particles-per-cubic-foot</summary>
    ParticlesPerCubicFoot = 47968,
    /// <summary>47969 - particles-per-cubic-meter</summary>
    ParticlesPerCubicMeter = 47969,
    /// <summary>47970 - picocuries-per-liter</summary>
    PicocuriesPerLiter = 47970,
    /// <summary>47971 - becquerels-per-cubic-meter</summary>
    BecquerelsPerCubicMeter = 47971,
    /// <summary>47972 - grains-of-water-per-pound-dry-air</summary>
    GrainsOfWaterPerPoundDryAir = 47972,
    /// <summary>47973 - degree-hours-celsius</summary>
    DegreeHoursCelsius = 47973,
    /// <summary>47974 - degree-hours-fahrenheit</summary>
    DegreeHoursFahrenheit = 47974,
    /// <summary>47975 - degree-minutes-celsius</summary>
    DegreeMinutesCelsius = 47975,
    /// <summary>47976 - degree-minutes-fahrenheit</summary>
    DegreeMinutesFahrenheit = 47976,
    /// <summary>47977 - degree-seconds-celsius</summary>
    DegreeSecondsCelsius = 47977,
    /// <summary>47978 - degree-seconds-fahrenheit</summary>
    DegreeSecondsFahrenheit = 47978,
    /// <summary>47979 - microseconds</summary>
    Microseconds = 47979,
    /// <summary>47980 - nanoseconds</summary>
    Nanoseconds = 47980,
    /// <summary>47981 - picoseconds</summary>
    Picoseconds = 47981
}
