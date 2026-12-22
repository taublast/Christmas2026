// Writes <file>.br at brotli's top level. Usage: node dev/brotli.js <file>
const zlib = require('zlib'), fs = require('fs');
const file = process.argv[2], data = fs.readFileSync(file);
fs.writeFileSync(file + '.br', zlib.brotliCompressSync(data, { params: {
    [zlib.constants.BROTLI_PARAM_QUALITY]: 11,
    [zlib.constants.BROTLI_PARAM_LGWIN]: 24,
    [zlib.constants.BROTLI_PARAM_SIZE_HINT]: data.length } }));
